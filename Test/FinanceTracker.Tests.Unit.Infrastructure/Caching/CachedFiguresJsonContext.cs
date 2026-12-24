using System.Text.Json.Serialization;

namespace FinanceTracker.Tests.Unit.Infrastructure.Caching;

/// <summary>
/// Writes <see cref="CachedFigures"/> for the cache tests.
/// </summary>
[JsonSerializable(typeof(CachedFigures))]
public sealed partial class CachedFiguresJsonContext : JsonSerializerContext;
