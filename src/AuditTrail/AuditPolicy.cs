namespace AuditTrail;

/// <summary>Opt this entity into auditing. Unmarked fields are skipped.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class AuditableAttribute : Attribute { }

/// <summary>Store the old and new values of this scalar field.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class AuditIncludeAttribute : Attribute { }

/// <summary>Record that the field changed without storing either value.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class AuditRedactAttribute : Attribute { }
