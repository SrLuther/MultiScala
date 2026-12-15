# User guide

The native desktop window provides administrative controls. Visitors use the read-only public page on the local network and do not need an administrative account. The public listener must not expose drafts, credentials, management controls or administrative API routes.

The public interface is available at `/public`; it queries published schedules through `/api/public/schedules/{year}/{month}`. Only published schedules are listed and inactive employee records are excluded. Local HTTP checks verify the page and public schedule JSON, while the API smoke validates publication and the minimal data projection. A second-device LAN visit has not been tested. The Master network tab can generate a local QR code; displaying/scanning it and reaching the service from another device still need validation. Do not expose the server directly to the internet.
