# Administrator guide (planned)

The administrator role is intended to manage departments, groups, employees, hours, schedule rules, exceptions, schedule drafts, validation, publication, history, and exports. It must not create other administrators or change Master-only settings.

The current API/UI MVP supports creating and deactivating departments and employees, generating a monthly schedule draft, manually editing draft work/off entries, running structural 5x2 validation, publishing only a structurally valid draft, and restoring a published schedule as a separate draft. Published entries are immutable. Hour/coverage/leave/holiday constraints, administrator account management, and most administrative settings are not yet available. The interface is web-based; desktop-only operation has not been implemented or verified. See [the API contract](../src/MultiScala.Api/API_CONTRACT.md) for details.
