namespace ScrumPulse.Domain.Common;

/// <summary>Either the value, or why there is none.</summary>
public readonly union Result<T>(T, Failure) where T : notnull;

/// <summary>Why something was not possible. Closed, so a switch without a default covers every kind.</summary>
public closed record Failure(string Message);

public sealed record Invalid(string Message) : Failure(Message);

/// <summary>Does not exist, or belongs to another squad.</summary>
public sealed record Missing(string Message) : Failure(Message);

public sealed record AlreadyExists(string Message) : Failure(Message);
