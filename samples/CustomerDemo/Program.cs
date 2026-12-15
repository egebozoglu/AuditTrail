using AuditTrail;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

var options = new DbContextOptionsBuilder<CustomerDb>();
if (args is ["--sqlserver"])
{
    var connection = Environment.GetEnvironmentVariable("AUDIT_DEMO_SQLSERVER");
    if (string.IsNullOrWhiteSpace(connection) ||
        new SqlConnectionStringBuilder(connection).InitialCatalog != "AuditTrailDemo")
        throw new InvalidOperationException("Set AUDIT_DEMO_SQLSERVER with Database=AuditTrailDemo.");
    options.UseSqlServer(connection);
}
else if (args.Length == 0)
{
    options.UseSqlite("Data Source=:memory:");
}
else
{
    throw new ArgumentException("Run without arguments or pass --sqlserver.");
}

options.AddInterceptors(new AuditInterceptor(() => "demo-user"));
await using var db = new CustomerDb(options.Options);
if (db.Database.IsSqlite())
    await db.Database.OpenConnectionAsync(); // Keep the in-memory database alive.

await db.Database.EnsureCreatedAsync();
Console.WriteLine(db.Database.ProviderName);

var customer = new Customer
{
    CreditLimit = 50_000m,
    Phone = "demo-phone-1",
    PrivateNote = "never-log-this"
};
db.Customers.Add(customer);
db.SaveChanges();

customer.CreditLimit = 75_000m;
customer.Phone = "demo-phone-2";
await db.SaveChangesAsync();

// This write is outside the audit policy and produces no new audit entry.
customer.PrivateNote = "updated-private-note";
await db.SaveChangesAsync();

await using (var transaction = await db.Database.BeginTransactionAsync())
{
    customer.CreditLimit = 99_000m;
    await db.SaveChangesAsync();
    await transaction.RollbackAsync();
}

// Read from the database because rolling back does not rewind tracked objects.
var id = customer.Id;
db.ChangeTracker.Clear();
var restored = await db.Customers.SingleAsync(c => c.Id == id);
Console.WriteLine($"Credit limit after rollback = {restored.CreditLimit}");
Console.WriteLine($"Audit rows after rollback = {await db.AuditLogs.CountAsync(a => a.EntityId == id)}");

db.Customers.Remove(restored);
await db.SaveChangesAsync();

var logs = await db.AuditLogs.AsNoTracking().Where(a => a.EntityId == id).ToListAsync();
foreach (var log in logs.OrderBy(a => a.OccurredUtc))
    Console.WriteLine($"{log.Action} | {log.ActorId} | {log.ChangesJson}");
