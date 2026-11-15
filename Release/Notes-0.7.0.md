# GitFlow 0.7.0

GitFlow now has its own private source repository and update feed. Settings > App updates provides Check for updates and Update and restart. The app verifies the exact release installer, closes normally, installs using the existing per-user installer and reopens with the same settings folder. Technical update records remain available for recovery.

Install 0.7.0 with Setup once to enable future in-app updates. Extracted builds can check releases but cannot replace themselves in place. Existing tasks/history, queue configuration, credentials and the independent publisher remain untouched. No automatic startup update or queue activation.

Verification covers synthetic private HTTP/download/hash boundaries, cancellation, parent shutdown, failed install/verification, restart-profile preservation, nonvisual desktop workflow and hidden native startup. Actual Windows installation/upgrade/removal tests remain skipped at the user's direction; installer/restart lifecycle on an isolated Windows machine remains unverified. Artifacts are unsigned. No Unity-closed-host or external model-provider verification was performed.
