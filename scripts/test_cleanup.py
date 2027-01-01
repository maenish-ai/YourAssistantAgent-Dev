from pathlib import Path
import base64
import unittest
from unittest.mock import patch
import cleanup_workflow_runs as cleanup


class MainRetention(unittest.TestCase):
    workflow = "Build Windows Setup"

    def readme(self, run):
        body = "".join(f"[download](https://github.com/{cleanup.EXPECTED_REPOSITORY}/actions/runs/{i}/artifacts/42)"
                       for i in (run, 99)).encode()
        return dict(encoding="base64", size=len(body), content=base64.b64encode(body).decode())

    def simulate(self, links):
        older = dict(name=self.workflow, path=".github/workflows/build-windows.yml",
                     head_repository=dict(full_name=cleanup.EXPECTED_REPOSITORY),
                     head_branch="main", event="push", status="completed",
                     conclusion="success", run_attempt=1)
        runs = [dict(older, id=i) for i in (1, 2, 3)] + [dict(older, id=4, status="queued")]
        self.deleted = []

        def request(url, token, method="GET"):
            if method == "DELETE":
                self.deleted.append(int(url.split("/")[-1]))
            elif "contents/README" in url:
                return next(links)
            elif "artifacts?" in url:
                return dict(artifacts=[dict(expired=False)])
            elif "runs?" in url:
                return dict(workflow_runs=runs)
            else:
                return runs[int(url.split("/")[-1])-1]

        with patch.object(cleanup, "_request", side_effect=request):
            cleanup.cleanup_main("test", self.workflow, 5)

    def test_preserve_published_and_latest(self):
        self.simulate(iter([self.readme(1)]*2))
        self.assertEqual(self.deleted, [2])

    def test_new_pin_during_cleanup(self):
        self.simulate(iter([self.readme(1), self.readme(2)]))
        self.assertEqual(self.deleted, [])

    def test_unreadable_links_stop_cleanup(self):
        for invalid in (dict(encoding="none"), dict(self.readme(1), size=0), self.readme(99)):
            with self.assertRaises(ValueError):
                self.simulate(iter([invalid]))
            self.assertEqual(self.deleted, [])

    def test_dev_scope_and_evidence(self):
        base = dict(name=self.workflow, path=".github/workflows/build-windows.yml",
                    head_repository=dict(full_name=cleanup.DEV_REPO),
                    head_branch="develop", event="push", status="completed",
                    conclusion="success", run_attempt=1)
        runs = {i: dict(base, id=i) for i in range(1, 13)}
        runs[1]["head_repository"] = dict(full_name=cleanup.EXPECTED_REPOSITORY)
        runs[2]["head_branch"] = "main"
        runs[3]["status"] = "in_progress"
        runs[4]["event"] = "pull_request"
        runs[5]["conclusion"] = "failure"
        deleted = []

        def request(url, token, method="GET"):
            self.assertTrue(url.startswith(cleanup.API_ROOT+"/repos/"+cleanup.DEV_REPO+"/actions/runs"))
            if "runs?" in url:
                return dict(workflow_runs=list(runs.values()))
            identifier = int(url.split("/runs/")[1].split("/")[0])
            if method == "DELETE":
                deleted.append(identifier)
            elif "artifacts?" in url:
                return dict(artifacts=[], total_count=int(identifier == 6))
            else:
                return dict(runs[identifier], run_attempt=2 if identifier == 7 else 1)

        with patch.object(cleanup, "_request", side_effect=request):
            cleanup.cleanup_main("test", self.workflow, 12, development=True)
        self.assertEqual(deleted, [8])

    def test_dev_rejects_wrong_context(self):
        for ref,event in (("refs/heads/main","push"),("refs/heads/develop","pull_request"),
                          ("refs/heads/develop","workflow_dispatch")):
            with patch.dict(cleanup.os.environ, GITHUB_REPOSITORY=cleanup.DEV_REPO,
                            GITHUB_TOKEN="test",GITHUB_REF=ref,GITHUB_EVENT_NAME=event), \
                    patch.object(cleanup,"_request") as request:
                with self.assertRaises(SystemExit):
                    cleanup.main()
                request.assert_not_called()

    def test_manual_probe_does_not_schedule_cleanup(self):
        workflow = Path(__file__).resolve().parents[1] / ".github/workflows/build-android.yml"
        job = workflow.read_text(encoding="utf-8").split("  cleanup_runs:\n", 1)[1]
        condition = next(line.strip() for line in job.splitlines() if line.strip().startswith("if:"))
        self.assertTrue(condition.startswith("if: ${{ !cancelled() && github.event_name == 'push' && ("))
