# AuditTrail

Track selected changes in EF Core 10. The interceptor adds an audit row to the same SaveChanges call as the business write. Only fields you select appear in the audit history.

## Install this preview

```sh
dotnet add package EgeBozoglu.AuditTrail --version 0.1.0-preview.1
```

Target .NET 10 and use a relational EF Core provider with transactions enabled.

## Choose the fields

```csharp
using AuditTrail;

[Auditable]
public class Customer
{
    [AuditInclude]
    public Guid Id { get; set; } = Guid.NewGuid();

    [AuditInclude]
    public decimal CreditLimit { get; set; }

    [AuditRedact]
    public string Phone { get; set; } = "";

    public string PrivateNote { get; set; } = "";
}
```

A limit change records the original and current values. A phone change produces only a marker. An edit to PrivateNote alone produces no audit entry.

## Configure your context

Add the following property to your DbContext and create a migration for the audit table.

```csharp
public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
```

Register the interceptor once while configuring your context. Supply the actor identifier from the current request or background job.

```csharp
options.AddInterceptors(new AuditInterceptor(() => currentUser.Id));
```

Load the customer with change tracking enabled, modify it, and call SaveChanges or SaveChangesAsync. An update to both the credit limit and phone produces a ChangesJson payload like this one.

```json
{
  "CreditLimit": { "Old": 50000, "New": 75000 },
  "Phone": { "Redacted": true }
}
```

## Preview limits

- Use a single non-sensitive, permanent Guid key marked with AuditInclude. Select scalar fields only. The actor identifier and entity key are stored as supplied.
- Original values come from the tracked snapshot. Detached writes, raw SQL, ExecuteUpdate and ExecuteDelete are outside this preview.
- Audit entries contribute to the affected-entry count. Keep transactions enabled so an audit insert failure rolls back the business change.
- Restrict direct access to the audit table separately.

[Run the SQLite and SQL Server sample](https://github.com/egebozoglu/AuditTrail/tree/main/samples/CustomerDemo) · [Source](https://github.com/egebozoglu/AuditTrail) · [MIT license](https://github.com/egebozoglu/AuditTrail/blob/main/LICENSE)
