# Local network service

## Desktop launch behavior

The desktop host starts its sibling server with two distinct ports:

- Administration listener: bound only to `127.0.0.1`; the native UI uses this listener for setup, login, administration and status.
- Public listener: bound to `0.0.0.0`; it permits only the separate read-only public schedule interface and published schedule reads. The administrative UI, authentication, status, setup, and admin APIs are denied on this listener.

On loopback, the native desktop client calls the administration API directly. The server does not serve administrative HTML to a browser; browsers are intended to show only `/public`.

The server exposes authenticated `GET /api/network` on the administration listener to report the current public port and private IPv4 URLs. These URLs are valid only while the app is running and may vary by network. Closing the desktop host stops its owned server. If a pre-existing MultiScala listener blocks startup, the desktop identifies its process when possible and offers to terminate that verified process only after a confirmation dialog; otherwise it provides a retry path without killing an unknown process.

## QR code, Firewall and verification

The Master network panel can generate a QR code locally/offline from the current public URL. `QrCodeService` accepts only absolute HTTP/HTTPS URLs without credentials and sends no URL to a remote QR service.

The Firewall panel can inspect matching rules and Windows network profiles. Mutations require explicit user confirmation and are constrained to the MultiScala server executable, one TCP port, Private profile, and `LocalSubnet`; elevation is requested only for mutation. The automated harness uses a fake runner and verifies refusal without confirmation and the rule scope. It has **not** changed any Firewall rule on this computer; real Windows/admin behavior remains unverified.

A listener bound to all interfaces does **not** prove that another device can connect. Firewall policy, Wi-Fi client isolation, routing, and network profile can prevent access. Verify the displayed URL from a second authorized device before relying on LAN functionality; do not expose the service to the public internet. See [API_CONTRACT.md](../src/MultiScala.Api/API_CONTRACT.md) and [TESTING.md](./TESTING.md).
