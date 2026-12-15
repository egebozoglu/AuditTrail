using AuditTrail;
using Microsoft.EntityFrameworkCore;

[Auditable]
public sealed class Customer
{
    [AuditInclude]
    public Guid Id { get; set; } = Guid.NewGuid();

    [AuditInclude]
    [Precision(18, 2)]
    public decimal CreditLimit { get; set; }

    [AuditRedact]
    public string Phone { get; set; } = "";

    // No policy means no field name or value in ChangesJson.
    public string PrivateNote { get; set; } = "";
}

public sealed class CustomerDb(DbContextOptions<CustomerDb> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
}
