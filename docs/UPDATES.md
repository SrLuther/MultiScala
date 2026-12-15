# Updates and releases

## Target

Future releases may be discovered through GitHub Releases. The app must continue to function offline. An update must be explicitly authorized by an administrator; advanced recovery controls remain a Master responsibility.

## Security requirements

- Verify a trusted digital signature over update metadata/package. SHA-256 detects corruption but is not proof of publisher authenticity by itself.
- Never ship a private signing key or privileged GitHub token in the app.
- Download to a temporary location, validate before use, back up user data, and use a helper process if the running executable cannot replace itself.
- Make compatibility between app version and database schema explicit. Avoid destructive downgrades; retain a recoverable previous executable and database backup.
- Report each stage and failure clearly, and leave the current installation/data usable when an update fails.

## Implemented locally

- `GitHubUpdateClient` reads stable releases from `SrLuther/MultiScala`, validates release metadata against a detached ECDSA/SHA-256 signature, verifies the signed package size/hash, rejects unsafe ZIP paths/symlinks/duplicates and caps archive entry count/expanded size before staging.
- `TransactionalUpdateInstaller` re-verifies the signature and hash, snapshots the database, prepares a sibling installation, preserves the old application tree, and attempts rollback if the replacement does not start.
- `UpdateHelperLauncher` starts the separately published helper only after explicit UI authorization; it requests elevation only when the installation directory is not writable and reports UAC cancellation without replacing files.
- The helper is published self-contained as a single-file executable with native-library self-extraction. The Windows x64 publish completed in the development environment; the real update/install/rollback lifecycle has not been run.

## Explicit limits

The embedded public trust anchor remains a placeholder and fails closed until a trusted public key is provisioned during release build. The production private key is external and must never be committed or packaged. A read-only GitHub Releases check found no published releases; no release was created. Local fixtures validate signatures/tampering and staging, and the transaction installer exercises a post-swap failure/rollback against a disposable app directory and SQLite database. This does not substitute for a production-key release or launching the actual helper/update in a disposable Windows VM. The desktop update tab displays installed version, changelog and trust-key status; the flow is disabled while the trust anchor is a placeholder. The draft-release workflow is manual and creates only a GitHub draft after explicit input and checks.
