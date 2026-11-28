using System.Text.Json.Serialization;
using eBRestarter.Infrastructure.Browsers.ObjectArchetypes.DTOs;

namespace eBRestarter.Infrastructure.Browsers.BehavioralComponents.Serialization;

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(ExtensionConfig))]
internal sealed partial class TabRestarterJsonContext : JsonSerializerContext;
