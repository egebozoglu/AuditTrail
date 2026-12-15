# AuditTrail

A small EF Core 10 interceptor for auditing selected fields on tracked writes. Business data and audit rows share one SaveChanges call. The sample uses synthetic customer data.

## Run the demo

Install the .NET 10 SDK. From the solution root, run

```sh
dotnet run --project samples/CustomerDemo
```

SQLite runs in memory. The demo inserts a customer, raises a limit from 50,000 to 75,000, changes an unlisted field, rolls back an increase to 99,000 and finally deletes the customer. Expect a limit of 75,000 and two audit rows after rollback. The final history contains one insert, one update and one delete.

```json
{
  "CreditLimit": { "Old": 50000, "New": 75000 },
  "Phone": { "Redacted": true }
}
```

For SQL Server, set `AUDIT_DEMO_SQLSERVER` to a local connection string with `Database=AuditTrailDemo`. Use a dedicated empty development database. The sample calls EnsureCreated and leaves the audit history in place. It never drops the database. Example for Windows with SQL Server LocalDB installed, in PowerShell

```powershell
$env:AUDIT_DEMO_SQLSERVER = 'Server=(localdb)\MSSQLLocalDB;Database=AuditTrailDemo;Integrated Security=true;TrustServerCertificate=true'
dotnet run --project samples/CustomerDemo -- --sqlserver
```

## Use the library

1. Reference `src/AuditTrail/AuditTrail.csproj` and import `AuditTrail`.
2. Add `public DbSet<AuditLog> AuditLogs => Set<AuditLog>();` to the context. Use a migration to add the table in an existing application.
3. Mark the entity with `[Auditable]` and its permanent, non-sensitive Guid key with `[AuditInclude]`. See [Customer.cs](samples/CustomerDemo/Customer.cs).
4. Mark scalar properties with `[AuditInclude]` for both values or `[AuditRedact]` for a change marker only. Unmarked fields are omitted. Updates involving only omitted fields produce no audit entry.
5. Register the interceptor once on your context options. Supply a stable actor identifier from the current request or job. Keep secrets out of this identifier.

```csharp
options.AddInterceptors(new AuditInterceptor(() => currentUser.Id));
```

Load entities with tracking before editing or deleting them. Use normal SaveChanges or SaveChangesAsync. Their affected-entry counts include audit rows. Use a relational provider with transactions enabled. An audit write failure propagates to the caller. After an explicit rollback, discard the context or clear its tracked entities before reloading data.

## Preview boundaries

- One permanent Guid primary key per audited entity. Only explicitly selected scalar CLR properties are covered. Avoid including objects, collections or converted types that could serialize sensitive members.
- Old values come from the EF tracking snapshot. Detached updates, database-generated field changes, raw SQL, ExecuteUpdate and ExecuteDelete are outside this preview.
- Audit rows describe writes made through this context. The library does not protect the audit table from direct database edits. Protect access to both tables separately.

MIT licensed.
