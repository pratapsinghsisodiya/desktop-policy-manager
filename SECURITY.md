# Security and privacy

The program has no telemetry, update service or remote control. It makes no application-level network requests. Windows may resolve account names through domain services. The app records UTC times, account and target SIDs, original states, setting names and action outcomes in the local registry. These records are administrator-editable and do not rotate automatically. Restrict access and establish a retention schedule. Do not post personal identifiers or logs in public issues.

Target values live under HKEY_USERS for the selected SID, in Software/Microsoft/Windows/CurrentVersion/Policies/Explorer or ActiveDesktop. The registry is shared with other management tools. Backup writes, policy changes and audit writes are separate operations. Concurrent administrative changes and unexpected exits can leave stale records. Avoid domain-managed targets and preserve a known-good system backup.

Report security concerns privately through GitHub private vulnerability reporting when enabled. Otherwise request a private channel from the maintainer without publishing sensitive details. Include the release, Windows edition and sanitized reproduction steps.

The manager requests the Windows secure credential dialog after elevation. The application handles the password briefly in unmanaged memory for local Windows LogonUser verification, checks the returned SID against the elevated account and clears the buffers. It does not save or log passwords. Windows may contact a domain controller and audit attempts. Install only a reviewed build in an administrator-controlled folder. This launch check does not protect an open session, old copies, other tools or the registry from an administrator.
