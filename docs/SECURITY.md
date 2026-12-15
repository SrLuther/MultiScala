# Security

## Requirements

- Hash passwords using a current, salted, deliberately expensive password-hashing algorithm (for example Argon2id, or a documented equivalent). Never store or log plaintext credentials.
- Enforce roles in server-side handlers, not only by hiding UI controls. Disabled accounts must not authenticate; login attempts should be rate-limited or throttled.
- Use secure session handling, CSRF defenses for cookie-authenticated writes, strict input validation, and safe output encoding.
- Public endpoints return only published schedules and the minimum employee identifiers/display names needed for consultation. Drafts, credentials, administrative metadata, and database files are never public.
- Validate and constrain uploaded images. Keep secrets and signing private keys outside the repository and shipped executable.
- Record significant administrative actions without recording secrets.

## Local threat boundary

SQLite is a local file. Anyone with sufficient access to the Windows account or machine may copy, replace, or inspect it. The application cannot enforce a security boundary against a machine administrator. Restrict the data directory's ACLs and protect backups; explain this boundary to the owner.

## Current MVP controls and limits

The API uses salted password hashes, server-side session lookup, `HttpOnly`/`SameSite=Strict` session cookies, and temporary login throttling; smoke coverage checks hashing, lockout, administrator creation/login and denies all 13 tested Master-only account/company/logo/audit/backup operations with HTTP 403. The public listener returns only a minimal projection of published schedules and denies admin, auth, status, write, and root paths; the desktop-admin listener is loopback-only. Logo upload tests accept a valid PNG and reject unsupported/truncated payloads; the file path is not exposed. No security certification is implied: CSRF controls, production cookie/TLS posture, detailed audit review, comprehensive public-data review, dependency security review, full UI role-flow testing, and LAN reachability from a second device remain pending. No real Firewall rule was changed.
