#!/usr/bin/env bash
# Checks the document links of the repository's .md files: every relative link, its #anchor, and every backticked path
# that starts with a top folder. Prints file:line per dead link and exits 1; external links are not fetched.
#
#   check-links.sh [root]   root: the repository to check (default: the one holding this script)
#
# The files are git's (tracked, or new and not ignored); a copy without .git is walked instead.
set -euo pipefail

root=${1:-$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)}

python3 -I - "$root" << 'PY'
import fnmatch
import itertools
import os
import posixpath
import re
import subprocess
import sys
import unicodedata
from urllib.parse import unquote

root = os.path.realpath(sys.argv[1])
TOP_FOLDERS = ('engineering/', 'product/', '.github/', '.claude/')
# Plans and version tracks name files as they were, or as they are planned to be; rule files change on their own schedule.
SKIPPED_DOCUMENTS = ('engineering/planning/', '.claude/rules/')
UNTRACKED_FOLDERS = {'.git', '.local', 'node_modules', 'bin', 'obj', 'dist', '.vite', 'TestResults', 'coverage'}


def git(*arguments):
    return subprocess.run(['git', '-C', root, *arguments], capture_output=True, text=True)


top = git('rev-parse', '--show-toplevel')
in_git = top.returncode == 0 and os.path.realpath(top.stdout.strip()) == root
if in_git:
    listed = git('ls-files', '-z', '--cached', '--others', '--exclude-standard').stdout.split('\0')
    files = {path for path in listed if path and os.path.exists(os.path.join(root, path))}
else:
    files = set()
    for folder, folders, names in os.walk(root):
        folders[:] = [name for name in folders if name not in UNTRACKED_FOLDERS]
        files.update(os.path.relpath(os.path.join(folder, name), root).replace(os.sep, '/') for name in names)
folders = {'.'}
for path in files:
    while '/' in path:
        path = path.rsplit('/', 1)[0]
        folders.add(path)
entries = files | folders


def read(path):
    with open(os.path.join(root, path), encoding='utf-8-sig') as stream:
        return stream.read()


def blank(text):
    return re.sub(r'[^\n]', ' ', text)


def prose(text):
    """The text with front matter, fenced blocks and comments blanked; offsets and line numbers stay."""
    lines = text.split('\n')
    fence = None
    front = lines[0] == '---'
    for index, line in enumerate(lines):
        if front:
            front = index == 0 or line != '---'
            lines[index] = ''
            continue
        marker = re.match(r'\s*(`{3,}|~{3,})(.*)', line)
        if fence:
            if marker and marker[1].startswith(fence) and not marker[2].strip():
                fence = None
            lines[index] = ''
        elif marker and not (marker[1][0] == '`' and '`' in marker[2]):
            fence = marker[1]
            lines[index] = ''
    return re.sub(r'<!--.*?-->', lambda match: blank(match[0]), '\n'.join(lines), flags=re.S)


# A code span may wrap onto the next line, never past a blank one.
CODE_SPAN = re.compile(r'(?<!`)(`+)(?!`)((?:(?!\n[ \t]*\n).)+?)(?<!`)\1(?!`)', re.S)


def slug(heading):
    codes = []
    text = CODE_SPAN.sub(lambda match: codes.append(match[2]) or '\0%d\0' % (len(codes) - 1), heading)
    text = re.sub(r'!?\[([^\]]*)\](\([^)]*\)|\[[^\]]*\])', r'\1', text)
    text = re.sub(r'<[^>]+>', '', text)
    text = re.sub(r'(?<!\w)(_{1,2})(?=\S)(.+?)(?<=\S)\1(?!\w)', r'\2', text)
    text = re.sub(r'\0(\d+)\0', lambda match: codes[int(match[1])], text)
    kept = (c for c in text.strip().lower() if c in ' -' or unicodedata.category(c)[0] in 'LMN'
            or unicodedata.category(c) == 'Pc')
    return ''.join(kept).replace(' ', '-')


anchor_cache = {}


def anchors(path):
    if path not in anchor_cache:
        text = prose(read(path))
        found, seen, previous = set(), {}, ''
        for line in text.split('\n'):
            heading = re.match(r' {0,3}#{1,6}[ \t]+(.*?)(?:[ \t]+#+)?[ \t]*$', line)
            title = heading[1] if heading else None
            if title is None and re.match(r' {0,3}(=+|-+)[ \t]*$', line) and re.match(r' {0,3}[^\s#>|*+-]', previous):
                title = previous.strip()
            if title is not None:
                name = slug(title)
                count = seen.get(name, 0)
                seen[name] = count + 1
                found.add(name if count == 0 else '%s-%d' % (name, count))
            previous = line
        found.update(re.findall(r'<[^>]+\s(?:id|name)="([^"]+)"', text))
        anchor_cache[path] = found
    return anchor_cache[path]


def anchor_problem(path, anchor):
    if path in folders:
        path = posixpath.normpath(posixpath.join(path, 'README.md'))
    if not anchor or path not in files or not path.lower().endswith('.md'):
        return None
    return None if anchor in anchors(path) else 'no such heading'


def link_problem(document, target):
    if re.match(r'[A-Za-z][A-Za-z0-9+.-]*:|//', target):
        return None
    path, _, anchor = target.partition('#')
    path = unquote(path.split('?')[0])
    if not path:
        destination = document
    elif path.startswith('/'):
        destination = posixpath.normpath(path.lstrip('/') or '.')
    else:
        destination = posixpath.normpath(posixpath.join(posixpath.dirname(document), path))
    if destination == '..' or destination.startswith('../'):
        return 'leaves the repository'
    if destination not in entries:
        return 'no such file'
    return anchor_problem(destination, unquote(anchor))


def alternatives(path):
    """{a,b} names each of the two; {Name}, <name> and … stand for any one."""
    pieces = re.split(r'(\{[^{}]*\}|<[^<>]*>|…|\.\.\.)', path)
    choices = [piece[1:-1].split(',') if piece[:1] == '{' and ',' in piece
               else ['*'] if index % 2 else [piece] for index, piece in enumerate(pieces)]
    return [''.join(parts) for parts in itertools.product(*choices)]


def matches(pattern):
    if '*' not in pattern:
        return pattern in entries
    parts = pattern.split('/')
    return any(len(entry.split('/')) == len(parts) and all(map(fnmatch.fnmatchcase, entry.split('/'), parts))
               for entry in entries)


def path_problem(document, span):
    words = span.split()
    if not words or not words[0].startswith(TOP_FOLDERS):
        return None, None
    target = words[0].rstrip('.,;:)')
    path, _, anchor = target.partition('#')
    path = re.sub(r':\d+(-\d+)?$', '', path).rstrip('/')
    for name in alternatives(path):
        # A path is read from the root, else from the document's folder; an ignored local file is no dead path.
        if '**' in name or matches(name) or matches(posixpath.join(posixpath.dirname(document), name)):
            continue
        if in_git and git('check-ignore', '-q', '--no-index', '--', name).returncode == 0:
            continue
        return target, 'no such path'
    return target, anchor_problem(path, anchor)


dead = []
documents = sorted(path for path in files
                   if path.lower().endswith('.md') and not path.startswith(SKIPPED_DOCUMENTS))
if not documents:
    sys.exit('check-links: no .md file under %s' % root)
for document in documents:
    text = prose(read(document))
    found = []
    for span in CODE_SPAN.finditer(text):
        target, problem = path_problem(document, span[2])
        if problem:
            found.append((span.start(), target, problem))
    text = CODE_SPAN.sub(lambda match: re.sub(r'[^\n]', 'x', match[0]), text)
    links = itertools.chain(
        re.finditer(r'\]\(\s*(<[^<>\n]*>|(?:[^\s()]|\([^\s()]*\))+)(?:\s+(?:"[^"]*"|\'[^\']*\'))?\s*\)', text),
        re.finditer(r'^ {0,3}\[[^\]^\n]+\]:[ \t]*(<[^<>\n]*>|\S+)', text, re.M),
        re.finditer(r'<(?:a|img|source)\b[^>]*?\s(?:href|src|srcset)="([^"]+)"', text))
    for link in links:
        target = link[1].strip('<>')
        problem = link_problem(document, target)
        if problem:
            found.append((link.start(1), target, problem))
    dead.extend('%s:%d: dead link: %s (%s)' % (document, text.count('\n', 0, offset) + 1, target, problem)
                for offset, target, problem in sorted(found))
for line in dead:
    print(line)
print('check-links: %d document(s), %d dead link(s)' % (len(documents), len(dead)))
sys.exit(1 if dead else 0)
PY
