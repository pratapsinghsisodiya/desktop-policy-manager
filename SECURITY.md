# Security and privacy

The program has no telemetry, update service or remote control. It makes no application-level network requests. Windows may resolve account names through domain services. The app records UTC times, account and target SIDs, original states, setting names and action outcomes in the local registry. These records are administrator-editable and do not rotate automatically. Restrict access and establish a retention schedule. Do not post personal identifiers or logs in public issues.

Target values live under HKEY_USERS for the selected SID, in Software/Microsoft/Windows/CurrentVersion/Policies/Explorer or ActiveDesktop. The registry is shared with other management tools. Backup writes, policy changes and audit writes are separate operations. Concurrent administrative changes and unexpected exits can leave stale records. Avoid domain-managed targets and preserve a known-good system backup.

Report security concerns privately through GitHub private vulnerability reporting when enabled. Otherwise request a private channel from the maintainer without publishing sensitive details. Include the release, Windows edition and sanitized reproduction steps.

The IPC pilot uses an encrypted local key file for app access. No Windows password is handled by the app. Windows manages elevation. The shared login cannot prevent tampering, offline guesses, access via other tools or use of an already open session. Install only in a trusted administrator-controlled directory. Never publish the access file or password.