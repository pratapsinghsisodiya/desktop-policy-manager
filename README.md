# Desktop Policy Manager

A Windows desktop tool for administrators who need to set or restore individual restrictions on a signed-in user's profile. Built with C# and Windows Forms for Windows x64 and .NET Framework 4.8.

**Status** — 1.7.5 release candidate, unsigned. Windows testing and signing approval are pending. This app changes the Windows registry with administrator privileges. Test on a designated non-production PC before deployment.

## Private package and audit

IT runs the packaged setup once with Windows administrator approval. Choose one application login per PC, with a password of 12 or more characters. Keep the installer with IT. A personal Windows login is still needed for attribution. The installed executable checks its Program Files path and machine-protected registration before normal launch, elevation and taskbar startup. Public unsigned build artifacts omit the private branding package.

Keep Audit.xlsx closed while using the manager. Copying the workbook does not protect the data in it. The registration prevents ordinary file copying and does not prevent an administrator rebuilding the open source program, reimaging a machine or deploying a fresh installation. Use Forgot password with the named Windows administrator enrolled at installation or during the in-place 1.6 upgrade. Windows verifies the password. Recovery rotates only the application login key and records the event. Keep Excel closed. Do not delete the designated Windows account. No fallback recovery account is provisioned.

Audit.xlsx is regenerated from local machine history under HKLM\\SOFTWARE\\OpenDesktopPolicyManager\\Audit15 at launch and on policy requests and verification. The workbook records the session user, administrator, application account, device, local time and offset, target name and SID, policy, action and outcome. A request without verification requires investigation. Verification covers registry writes, not visible Windows behavior. User edits to the report are overwritten. Keep the folder private and never publish a customer workbook.

## User guide

1. Sign in to the target account. Switch to an administrator without signing out.  
2. Choose Reload users and check the target name and account ID (SID).  
3. Choose one restriction, check the confirmation and select Yes to proceed.  
4. Save work. Sign the target user out and back in to check the result.  
  
Enable restriction applies the rule in that row to the selected user only.  
Disable & restore turns off that restriction and restores its saved setting.  
For example, disabling the right-click restriction brings back the menus if no other policy blocks them. It leaves the mouse and the account active.  
  
Enabled = the restriction is set.  
Disabled = the restriction is explicitly off.  
Not configured = this user has no value for the rule. Windows uses its defaults or other applicable policies.  
Protected = the app cannot safely change this row. A backup may be missing or the value may be custom. Ask the administrator who manages it.

## Hide all drives

Select a signed-in user. In **Hide all drives**, choose **Enable** to hide A-Z in This PC or **Disable** to return to the saved setting. Confirm and sign the user out and back in. This changes visibility only. Direct paths may still work.

For a previous partial selection, use Disable first. A setting without a matching backup is protected.

## Troubleshooting and taskbar

Use Diagnostics after a full sign-out and sign-in. Compare the user and machine values and verify the desktop separately. The legacy recent documents policy may have no visible effect on modern Start. The network rule removes menu commands only. Test each setting separately.

Hide taskbar registers a standard-user helper at sign-in. Install under Program Files. Turn off Windows auto-hide first. Keep a desktop shortcut and a separate administrator account. Disable before uninstall. This experimental Explorer window behavior may leave a gap, flash or fail after updates. Sign out and back in to verify each change.

## Controls

- Desktop and Explorer context menus, desktop icons, wallpaper controls and theme changes
- Windows-key shortcuts, taskbar menus, Run and recent documents
- Control Panel and Settings, Explorer Folder Options and network-drive menu commands

These are per-user preferences and restrictions. They do not enforce kiosk isolation. Availability varies by Windows edition and build. Verify the actual effect after signing in again.

## Build and check

From the repository root, use a Windows development machine with .NET SDK 10 and the .NET Framework 4.8 targeting pack.

```text
dotnet run --project tests/Checks.csproj -c Release
dotnet build src/DesktopPolicyManager.csproj -c Release
```

Checks use temporary test keys under the runner account, separate from live policy settings. The desktop output is in `src/bin/Release/net48`. The GitHub Actions workflow builds unsigned artifacts only. Review code and follow local application-control rules before running. Do not weaken Windows security to run a build.

## Install and use

1. For an approved build, place the EXE and accompanying configuration file in a dedicated administrator-controlled folder. Keep another administrator account available.
2. Sign in the target user and switch to an administrator. Open the app and select **Reload users**. The running administrator is excluded. Other administrators may still appear.
3. Check the account name and SID. Select **Enable restriction** for one restriction and read the confirmation before proceeding. Cancel if another tool manages the setting.
4. Sign the target user out and back in. Save work first. Verify the result and check a second account for unintended changes.
5. Select **Disable & restore** to restore the saved original state. Protected settings have an unsupported value or no usable backup. Do not change their registry entries manually.

## Recovery and removal

Restore each change, sign in again and verify before deleting the executable. Deleting the program does not restore policies. For a failed operation, stop, refresh and compare the workstation baseline. Do not mix policy managers. This edition uses separate backup storage and cannot undo a legacy edition's changes. Recover from your approved system backup if necessary.

The 64-bit registry location `HKLM\SOFTWARE\OpenDesktopPolicyManager` holds local backup and audit records. OriginalValues stores 10 for absent and 11 for explicit zero under each SID. Keep these records while any changes remain. Follow local retention rules when decommissioning. See [security and privacy](SECURITY.md).

## Code signing policy

No signing provider has approved this project yet. Releases must identify unsigned builds. The repository owner acts as initial maintainer, reviewer and release approver. External changes require maintainer review. Signing requires an explicit release decision and MFA for repository and signing access. See [release procedure](RELEASE.md).

## Licence and support

Apache License 2.0, see [LICENSE](LICENSE). No activation, subscription or seat limit. Anyone may offer optional deployment, operator training and annual support under a separate service agreement. The app continues working if support ends.

### Touch test
Windows taskbar → Disable requests immediate hiding and registers the per-user sign-in helper. A temporary on-demand task uses the selected interactive Windows account at limited privilege, then is removed. Windows taskbar → Enable removes the sign-in entry and requests restoration. No changes to Windows Personalization are required. Hidden (mask) indicates an empty drawing region on the detected primary taskbar. Fallback only cannot guarantee edge behavior. If helper launch is blocked, open the installed app normally on the selected user's desktop. Sign out and back in if restoration fails. Test edge gestures on actual hardware. The helper is not a security boundary.

### Quick Settings
Use Remove Quick Settings (Wi-Fi and volume) for the selected user. Restart the PC after applying or restoring the restriction. Microsoft lists Windows 11 22H2 and later on Pro, Enterprise, Education and IoT Enterprise. Test Win+A and the original swipe. The rule does not disable networking or audio, or control the entire taskbar.

### Optional per-user edge swipe restriction
Select the signed-in target and use Block Windows edge swipes (all edges). Enable restriction writes AllowEdgeSwipe=0 only under that account's Software\\Policies\\Microsoft\\Windows\\EdgeUI. Disable & restore returns the original value or removes the entry if previously absent. This may suppress side gestures as well as bottom swipes. No overlay or system-wide gesture filter is installed. Sign out and back in and test both the center and right edge. Microsoft lists the Group Policy mapping under user and computer configuration, while the MDM policy is device-only. There is no machine policy fallback. Windows Home and specific touch builds may ignore the user setting. Quick Settings is separate and also affects keyboard access.
