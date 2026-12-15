# Deployment

## Current package

The native Windows x64 package is a folder/archive with `MultiScala.exe` (WinForms desktop host), `MultiScala.Server.exe` (local API server), the server `wwwroot/` content, and native SQLite dependencies such as `e_sqlite3.dll`. Launch the desktop executable; it starts the sibling server and hosts the administrative UI. Closing the desktop host stops the server process it owns. If another MultiScala server is already running, the desktop app refuses to attach or terminate it; stop that process yourself and retry.

The package output is `artifacts/win-x64-desktop/`, archived to `artifacts/MultiScala-win-x64-desktop.zip`. The earlier browser-only `artifacts/win-x64/` and `artifacts/MultiScala-win-x64.zip` are preserved and are not the native app. Keep the complete extracted folder together; do not distribute only `MultiScala.exe`.

## Runtime and data

Target environment is Windows 10/11 x64. The app uses a local SQLite database; by default it belongs under the user's local application data, not beside the executable. A custom setup path is supported. The Master area includes managed SQLite backup, integrity verification, and confirmed restore with a pre-restore snapshot. These flows are implemented and covered by service/API smoke tests, but have not yet been exercised end-to-end in the desktop UI. Keep independent backups before production use.

## Network access

The desktop starts one loopback administration listener and one public listener bound to all interfaces. The public listener allows only the separate public schedule site and published schedule API. Firewall changes are never made during packaging; the Master area can request a narrowly scoped rule after explicit confirmation, and its command contract is covered with a fake runner rather than a real Windows rule change. Whether other devices can reach the public URL depends on host firewall/network policy and must be verified from a second device before relying on LAN access. The project contains a signed-manifest update client, staging, and transactional helper; the production trust key is not provisioned and no signed release has been published. The ZIP is a portable x64 package, not an installer, and has not been certified on a clean machine.

## Release controls

`Directory.Build.props` is the single source for the unreleased application version. CI builds/tests and can upload a Windows package artifact; this is not a GitHub Release. The separate, manually dispatched draft-release workflow requires explicit confirmation, a matching version tag, an externally provisioned public trust key and protected private signing key, and successful validation before creating a **draft** release. It does not publish it. No release was created or published during this work. Repository visibility, Firewall rules, and external releases are never changed automatically.
