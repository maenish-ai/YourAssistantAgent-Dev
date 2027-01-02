# Resume YourAssistantAgent 2.0

Read GOAL_2.md first, then the current section of SESSION_HANDOFF.md and WORK_QUEUE.md on the latest develop. GOAL_2.md supersedes CLOUD_GOAL.md and historical instructions. Respect pauses, active reservations and saved branches. Claim INTEGRATE once before coding. Keep all implementation, checkpoints, testing and fixes in maenish-ai/YourAssistantAgent-Dev. Preserve the archive. Before handoff, push a privacy-reviewed checkpoint to the development repository and record its branch, SHA, evidence and next action. Never rely on local state alone across accounts. Integrate as one batch on develop. No production writes until full acceptance. Report new evidence in Arabic.

## Release boundary

Use the public maenish-ai/YourAssistantAgent-Dev repository on develop only. The owner approved public development. Never include credentials, local job data or private content. Keep tested commits locally while GitHub access is unavailable. Never fall back to publishing intermediate work to maenish-ai/YourAssistantAgent. Its main is reserved for the final tested release after the full goal passes. Review the complete change set for private data, fetch the latest production base, integrate without force, then verify production CI, downloads and cleanup. Keep private CI off unless zero cost is verified.
