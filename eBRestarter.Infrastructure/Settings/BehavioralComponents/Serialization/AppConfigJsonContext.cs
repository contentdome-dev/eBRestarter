using System.Text.Json.Serialization;
using eBRestarter.Core.Domain.ValueObjects;

namespace eBRestarter.Infrastructure.Settings.BehavioralComponents.Serialization;

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(AppConfig))]
internal sealed partial class AppConfigJsonContext : JsonSerializerContext;
