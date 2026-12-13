using eBRestarter.Domain.ValueObjects;
using System.Text.Json.Serialization;

namespace eBRestarter.Infrastructure.Settings.BehavioralComponents.Serialization;

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(AppConfig))]
internal sealed partial class AppConfigJsonContext : JsonSerializerContext;
