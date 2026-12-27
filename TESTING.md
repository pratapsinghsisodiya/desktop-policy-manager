# Windows test record

Record build, Windows version, date, test operator and evidence reference privately. Empty cells are untested.

|Restriction|Registry value|Enable|Restore|Other account unchanged|
|---|---|---|---|---|
|Remove desktop and Explorer right-click menus|NoViewContextMenu| | | |
|Hide desktop icons and shortcuts|NoDesktop| | | |
|Disable Windows-key shortcuts|NoWinKeys| | | |
|Remove taskbar context menus|NoTrayContextMenu| | | |
|Restrict the Run command|NoRun| | | |
|Restrict Control Panel and Settings|NoControlPanel| | | |
|Restrict Explorer Folder Options|NoFolderOptions| | | |
|Prevent theme changes|NoThemesTab| | | |
|Restrict the wallpaper settings interface|NoChangingWallPaper| | | |
|Hide recent documents from Start|NoRecentDocsMenu| | | |
|Remove network drive mapping commands|NoNetConnectDisconnect| | | |

Also check cancelled confirmation, unloaded profile, running administrator exclusion, custom values, missing backups, independent rollback of two settings, failed writes, restart and audit outcomes. Record unsupported OS behavior separately.

## Windows 11 release gate

Keep the candidate internal until the following checks pass on the target Windows 11 edition and build. Run DesktopPolicyCheck normally from the affected standard account before the test, after enabling each rule and signing back in, and after restoring it and signing back in. Close and reopen the checker each time. Record actual visible behavior separately. A shell response does not prove enforcement. Check an independent account after each change. Skip protected values. Stop if rollback fails.

|Hide all drives|NoDrives A-Z, verify This PC| | | |
|Taskbar auto-hide|Check pointer away and at screen edge in the target session| | | |

The legacy recent documents menu may be absent. Mark unsupported features explicitly. Do not treat the Windows Server smoke test or an absent taskbar on the runner as a desktop pass.

Test the startup gate on an isolated Windows desktop with a disposable local administrator. Confirm cancel exits before the user list, a different account fails, the matching password opens the manager, and a relaunch requires fresh authentication even from an elevated terminal. Observe lockout limits. Never put credentials in reports or CI. Do not deploy before testing the secure prompt and all 13 controls.
