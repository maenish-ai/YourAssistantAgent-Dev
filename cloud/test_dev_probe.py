import unittest
from unittest.mock import patch

import ci_live_images as live


class DevConsent(unittest.TestCase):
    def setUp(self):
        self.env = dict(GITHUB_ACTIONS="true", GITHUB_REPOSITORY="maenish-ai/YourAssistantAgent-Dev",
                        GITHUB_REF="refs/heads/develop", GITHUB_ACTOR="maenish-ai",
                        GITHUB_EVENT_NAME="workflow_dispatch", GITHUB_RUN_ATTEMPT="1")
        self.event = {"repository": {"private": False}, "inputs": {"public_boat_consent": "true"}}

    def test_only_initial_owner_dispatch(self):
        live.check_dev_consent(self.env, self.event)
        for name, value in dict(GITHUB_ACTIONS="false", GITHUB_REPOSITORY="other/repo",
                                GITHUB_REF="refs/heads/main", GITHUB_ACTOR="other",
                                GITHUB_EVENT_NAME="push", GITHUB_RUN_ATTEMPT="2").items():
            with self.subTest(name=name), self.assertRaises(PermissionError):
                live.check_dev_consent({**self.env, name: value}, self.event)

    def test_no_implicit_consent_or_private_runs(self):
        for event in ({}, dict(self.event, inputs={}), dict(self.event, repository={"private": True}),
                      dict(self.event, inputs={"public_boat_consent": "false"})):
            with self.assertRaises(PermissionError):
                live.check_dev_consent(self.env, event)

    def test_no_substitutions(self):
        with patch.dict(live.scene_check.IMAGE_PLANS, {"قارب شراعي": ("boat", "changed")}):
            with self.assertRaises(PermissionError):
                live.check_dev_consent(self.env, self.event)
        with patch.object(live.image_service, "VERIFIED_PROVIDERS", ()):
            with self.assertRaises(PermissionError):
                live.check_dev_consent(self.env, self.event)

    def test_campaign_requires_separate_and_exclusive_consent(self):
        campaign = dict(self.event, inputs={"public_campaign_consent":"true", "public_boat_consent":"false"})
        live.check_dev_consent(self.env, campaign, "dev-campaign")
        both = dict(self.event, inputs=dict(campaign["inputs"], public_boat_consent="true"))
        for env, event, mode in (
            (self.env, self.event, "dev-campaign"), (self.env, campaign, "dev-boat"),
            (self.env, both, "dev-campaign"), (self.env, both, "dev-boat"),
            (self.env, campaign, "campaign"),
            (dict(self.env, GITHUB_RUN_ATTEMPT="2"), campaign, "dev-campaign"),
            (dict(self.env, GITHUB_EVENT_NAME="push"), campaign, "dev-campaign"),
        ):
            with self.assertRaises(PermissionError):
                live.check_dev_consent(env, event, mode)
