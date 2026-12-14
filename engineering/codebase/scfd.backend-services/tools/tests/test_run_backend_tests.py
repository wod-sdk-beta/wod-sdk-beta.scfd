import importlib.util
import json
from pathlib import Path
import subprocess
import tempfile
import unittest
from unittest.mock import patch


spec = importlib.util.spec_from_file_location("runner", Path(__file__).parents[1] / "run-backend-tests.py")
runner = importlib.util.module_from_spec(spec)
spec.loader.exec_module(runner)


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
        self.assertIn("--blame-hang-timeout", command)
        return ok

    def write_trx(self, outcome="Completed", passed=1, failed=0, skipped=0, aborted=0, total=1, results=None):
        if results is None:
            results = '<UnitTestResult outcome="Passed"/>' * passed + '<UnitTestResult outcome="NotExecuted"/>' * skipped
        self.trx.write_text(f"""<TestRun xmlns="urn:trx">
            <Results>{results}</Results>
            <ResultSummary outcome="{outcome}">
              <Counters passed="{passed}" failed="{failed}" notExecuted="{skipped}" aborted="{aborted}" total="{total}"/>
            </ResultSummary>
        </TestRun>""", encoding="utf-8")

    def test_completed_run_requires_a_successful_process_and_at_least_one_pass(self):
        self.write_trx(skipped=1, total=2)
        self.assertTrue(self.run_suite())
        self.assertFalse(self.run_suite(exit_code=1))
        self.write_trx(passed=0, total=0)
        self.assertFalse(self.run_suite())
        self.write_trx(passed=0, skipped=1)
        self.assertFalse(self.run_suite())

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
