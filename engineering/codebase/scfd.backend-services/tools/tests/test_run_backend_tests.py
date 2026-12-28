import importlib.util
import json
from pathlib import Path
import posixpath
import subprocess
import tempfile
import unittest
from unittest.mock import patch


spec = importlib.util.spec_from_file_location("runner", Path(__file__).parents[1] / "run-backend-tests.py")
runner = importlib.util.module_from_spec(spec)
spec.loader.exec_module(runner)


WORKFLOWS = runner.ROOT.parents[2] / ".github" / "workflows"
# The test projects these workflows leave out, each with its reason.
UNGATED = {
    "tests/Shared/Scfd.Tests.Shared.csproj": "support code the test tiers share; it holds no test",
}


def runner_arguments(workflow):
    """Collect the arguments of every run-backend-tests.py command in a workflow file, comments aside."""
    lines = workflow.read_text(encoding="utf-8").splitlines()
    arguments = set()
    for index, line in enumerate(lines):
        if line.lstrip().startswith("#") or "run-backend-tests.py" not in line:
            continue
        command, quote, _ = line.partition("run-backend-tests.py")[2].partition('"')
        words = command.split()
        # An unquoted command in a block continues over the lines that open with a flag or a folder.
        for following in () if quote else lines[index + 1:]:
            more = following.split()
            if not more or not (more[0].startswith("--") or (runner.ROOT / more[0]).is_dir()):
                break
            words += more
        arguments.update(word.rstrip("/") for word in words)
    return arguments


class BackendRunnerTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.folder = Path(temp.name)
        self.project = self.folder / "One.csproj"
        self.trx = self.folder / "tests.trx"
        report = patch.object(runner, "report")
        self.report = report.start()
        self.addCleanup(report.stop)

    def run_suite(self, exit_code=0):
        with patch.object(subprocess, "run", return_value=subprocess.CompletedProcess([], exit_code)) as call:
            ok = runner.run_suite(self.project, self.folder)
        command = call.call_args.args[0]
        self.assertIn("--no-build", command)
        self.assertEqual(command[command.index("--configuration") + 1], "Debug")
        self.assertIn("--blame-hang-timeout", command)
        return ok

    def write_trx(self, outcome="Completed", passed=1, failed=0, skipped=0, aborted=0, total=1, results=None):
        if results is None:
            results = '<UnitTestResult outcome="Passed"/>' * passed + '<UnitTestResult outcome="NotExecuted"/>' * skipped
        self.trx.write_text(f"""<TestRun xmlns="urn:trx">
            <Results>{results}</Results>
            <ResultSummary outcome="{outcome}">
              <Counters passed="{passed}" failed="{failed}" notExecuted="0" aborted="{aborted}" total="{total}"/>
            </ResultSummary>
        </TestRun>""", encoding="utf-8")

    def test_completed_run_requires_a_successful_process_and_at_least_one_pass(self):
        self.write_trx()
        self.assertTrue(self.run_suite())
        self.assertFalse(self.run_suite(exit_code=1))
        self.write_trx(passed=0, total=0)
        self.assertFalse(self.run_suite())
        self.write_trx(passed=0, skipped=1)
        self.assertFalse(self.run_suite())

    def test_a_skipped_test_fails_the_gate_and_is_named(self):
        self.write_trx(total=2, results="""
            <UnitTestResult testName="Sources.Passes" outcome="Passed"/>
            <UnitTestResult testName="Sources.Waits(value: 1)" outcome="NotExecuted"/>""")
        self.assertFalse(self.run_suite())
        output = str(self.report.call_args_list)
        self.assertIn("1 skipped", output)
        self.assertIn("Skipped `Sources.Waits`", output)
        self.assertNotIn("incomplete", output)

    def test_incomplete_run_with_all_reported_tests_green_still_fails(self):
        for settings in ({"outcome": "Aborted"}, {"aborted": 1}, {"total": 2}, {"results": ""},
                         {"results": '<UnitTestResult outcome="Failed"/>'}):
            with self.subTest(settings=settings):
                self.write_trx(**settings)
                self.assertFalse(self.run_suite())

    def test_missing_and_invalid_reports_fail(self):
        self.assertFalse(self.run_suite())
        for contents in ("<TestRun>", "<TestRun/>", "<TestRun><ResultSummary><Counters/></ResultSummary></TestRun>"):
            self.trx.write_text(contents, encoding="utf-8")
            self.assertFalse(self.run_suite())

    def test_summary_identifies_failed_methods_without_arguments_or_error_content(self):
        self.write_trx(passed=0, failed=1, results="""
            <UnitTestResult testName="Sources.Test(token: secret)" outcome="Failed" duration="00:00:01">
                <Output><ErrorInfo><Message>secret</Message></ErrorInfo></Output>
            </UnitTestResult>""")
        self.assertFalse(self.run_suite())
        output = str(self.report.call_args_list)
        self.assertIn("Failed `Sources.Test`", output)
        self.assertNotIn("secret", output)

    def test_publish_and_core_latest_workflows_run_every_test_project(self):
        projects = {path.relative_to(runner.ROOT).as_posix() for path in runner.ROOT.rglob("*.Tests.*.csproj")}
        self.assertLessEqual(set(UNGATED), projects, "an exception names a project that is gone")
        units = {path.relative_to(runner.ROOT).as_posix() for path in runner.unit_projects(runner.SOLUTION)}
        missed = []
        for workflow in ("publish-docker-image.yml", "publish-packages.yml", "core-latest.yml"):
            arguments = runner_arguments(WORKFLOWS / workflow)
            missed += [f"{workflow}: {project}" for project in sorted(projects - set(UNGATED))
                       if not (project in units and "--unit" in arguments or posixpath.dirname(project) in arguments)]
        self.assertEqual(missed, [])

    def test_unit_selection_includes_range_data_and_every_unit_and_architecture_project(self):
        selected = runner.unit_projects(runner.SOLUTION)
        self.assertIn("Be.Data.Tests.Unit", {project.stem for project in selected})
        expected = [project for folder in (runner.ROOT / "tests", runner.ROOT / "to-extract")
                    for tier in ("Unit", "Architecture") for project in folder.rglob(f"*.Tests.{tier}.csproj")]
        self.assertCountEqual(selected, expected)

    def test_prebuilt_gate_runs_new_solution_tiers_and_explicit_suites_without_rebuilding(self):
        solution = self.folder / "Test.slnx"
        solution.write_text("""<Solution><Folder Name="/Tests/">
            <Project Path="New/New.Tests.Unit.csproj" />
            <Project Path="Checks/Checks.Tests.Architecture.csproj" />
            <Project Path="Host/Host.csproj" />
            <Project Path="Shared/Scfd.Tests.Shared.csproj" />
        </Folder></Solution>""", encoding="utf-8")
        (self.folder / "Integration").mkdir()
        (self.folder / "Integration" / "Other.Tests.Integration.csproj").touch()
        with patch.object(runner, "ROOT", self.folder), patch.object(runner, "SOLUTION", solution), \
                patch("sys.argv", ["runner", "--prebuilt", "Release", "--unit", "Integration"]), \
                patch.object(subprocess, "run") as command, patch.object(runner, "run_suite", return_value=True) as suite:
            self.assertEqual(runner.main(), 0)
        command.assert_not_called()
        self.assertCountEqual([entry.args[0].stem for entry in suite.call_args_list],
                              ["New.Tests.Unit", "Checks.Tests.Architecture", "Other.Tests.Integration"])
        self.assertTrue(all(entry.args[2] == "Release" for entry in suite.call_args_list))

    def test_prebuilt_gate_rejects_missing_or_duplicate_project_selection(self):
        solution = self.folder / "Empty.slnx"
        solution.write_text("<Solution/>", encoding="utf-8")
        self.project.touch()
        for args in ([], ["--unit"], ["--solution"], [".", "."]):
            with self.subTest(args=args), patch.object(runner, "ROOT", self.folder), \
                    patch.object(runner, "SOLUTION", solution), patch("sys.stderr"), \
                    patch("sys.argv", ["runner", "--prebuilt", "Release", *args]), self.assertRaises(SystemExit) as error:
                runner.main()
            self.assertEqual(error.exception.code, 2)

    def test_restore_and_build_once_then_collect_every_suite_after_a_failure(self):
        for name in ("One", "Two"):
            (self.folder / name).mkdir()
            (self.folder / name / f"{name}.csproj").touch()
        with patch.object(runner, "ROOT", self.folder), patch("sys.argv", ["runner", "One", "Two"]), \
                patch.object(subprocess, "run", return_value=subprocess.CompletedProcess([], 0)) as call, \
                patch.object(runner, "run_suite", side_effect=[False, True]) as suite:
            self.assertEqual(runner.main(), 1)
        restore, build = (entry.args[0] for entry in call.call_args_list)
        self.assertEqual(restore[:2], ["dotnet", "restore"])
        self.assertEqual(build, ["dotnet", "build", restore[2], "--no-restore"])
        selected = json.loads(Path(restore[2]).read_text(encoding="utf-8"))["solution"]["projects"]
        self.assertEqual(selected, ["One/One.csproj", "Two/Two.csproj"])
        self.assertEqual([entry.args[1].name for entry in suite.call_args_list], ["One", "Two"])

    def test_build_failure_never_runs_stale_binaries(self):
        self.project.touch()
        completed = [subprocess.CompletedProcess([], code) for code in (0, 1)]
        with patch.object(runner, "ROOT", self.folder), patch("sys.argv", ["runner", "--solution", "."]), \
                patch.object(subprocess, "run", side_effect=completed) as call, patch.object(runner, "run_suite") as suite:
            self.assertEqual(runner.main(), 1)
        self.assertEqual(call.call_args.args[0][2], str(runner.SOLUTION))
        suite.assert_not_called()
