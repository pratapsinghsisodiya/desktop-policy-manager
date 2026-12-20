# Release procedure

1. Confirm publishing rights, project ownership and licensing. Use MFA. Review source, dependencies and workflow with a trusted reviewer. Enable private vulnerability reports.
2. Require green Windows CI. Test on an authorized machine with an approved build. Record OS edition, administrator and operator separation, rollback baseline and results. Never publish raw SIDs or customer screenshots.
3. For every row in TESTING.md verify both absent and disabled baselines, enable, sign-out/in, expected effect, disable and exact recovery. Stop on failed recovery.
4. After review, tag the tested commit. Publish a GitHub release with the actual build, licence, limitations, installation and recovery instructions and a SHA-256 checksum. State clearly whether it is unsigned. Include a Code signing policy heading and a link to the README policy. Never imply approval before it exists.
5. Review https://signpath.org/terms.html and apply at https://signpath.org/apply only after the project is active, publicly documented and released. Disclose privileged registry changes and paid support. Ask whether the project is eligible. Do not submit private or client-branded binaries.
6. After acceptance, follow the Foundation's required attribution, role list, privacy notice and repository/build verification rules. Require approval for every signing request. Verify signed product metadata, timestamp and publisher before distribution. Re-test under customer security rules.
