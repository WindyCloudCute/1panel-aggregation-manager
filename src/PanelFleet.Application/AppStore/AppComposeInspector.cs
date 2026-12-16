using System.Text;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace PanelFleet.Application.AppStore;

/// <summary>已安装应用编排与当前版本升级模板的比对结果。</summary>
public enum AppComposeStatus {
    /// <summary>除镜像标签外与模板一致，1Panel 默认升级不会丢失自定义内容。</summary>
    MatchesTemplate,

    /// <summary>检测到自定义编排；未显式允许时不得用目标版本模板覆盖。</summary>
    Customized,

    /// <summary>缺少模板或 YAML 无法可靠解析，无法确认覆盖是否安全。</summary>
    Unavailable
}

/// <summary>
/// 与 1Panel <c>isEditCompose</c> 等价的安全检查：除 <c>services.*.image</c> 外，
/// 当前编排与升级基准模板（<c>rawCompose</c>）必须语义一致。
/// 比较忽略映射键顺序和缩进/引号风格，但不忽略列表顺序与值。
/// </summary>
public static class AppComposeInspector {
    public static AppComposeStatus Compare(string? currentCompose, string? templateCompose) {
        if (string.IsNullOrWhiteSpace(templateCompose)) {
            return AppComposeStatus.Unavailable;
        }

        if (string.IsNullOrWhiteSpace(currentCompose)) {
            return AppComposeStatus.Customized;
        }

        if (!TryNormalize(currentCompose, out var current) || !TryNormalize(templateCompose, out var template)) {
            return AppComposeStatus.Unavailable;
        }

        return string.Equals(current, template, StringComparison.Ordinal)
            ? AppComposeStatus.MatchesTemplate
            : AppComposeStatus.Customized;
    }

    private static bool TryNormalize(string compose, out string normalized) {
        normalized = string.Empty;
        try {
            var stream = new YamlStream();
            stream.Load(new StringReader(compose));
            if (stream.Documents.Count != 1 || stream.Documents[0].RootNode is not YamlMappingNode root) {
                return false;
            }

            RemoveServiceImages(root);
            var builder = new StringBuilder();
            if (!WriteNode(root, builder)) {
                return false;
            }

            normalized = builder.ToString();
            return true;
        }
        catch (YamlException) {
            return false;
        }
    }

    /// <summary>对应 1Panel 的 removeComposeServiceImages：只删除每个服务下的顶层 image 字段。</summary>
    private static void RemoveServiceImages(YamlMappingNode root) {
        if (FindChild(root, "services") is not YamlMappingNode services) {
            return;
        }

        foreach (var entry in services.Children) {
            if (entry.Value is YamlMappingNode service) {
                RemoveChild(service, "image");
            }
        }
    }

    private static bool WriteNode(YamlNode node, StringBuilder builder) {
        switch (node) {
            case YamlMappingNode mapping:
                builder.Append('{');
                foreach (var entry in mapping.Children
                    .Select(pair => (Key: ScalarValue(pair.Key), Value: pair.Value))
                    .Where(pair => pair.Key is not null)
                    .OrderBy(pair => pair.Key, StringComparer.Ordinal)) {
                    WriteString(builder, entry.Key!);
                    builder.Append(':');
                    if (!WriteNode(entry.Value, builder)) {
                        return false;
                    }

                    builder.Append(',');
                }

                builder.Append('}');
                return mapping.Children.Count == mapping.Children
                    .Select(pair => (Key: ScalarValue(pair.Key), Value: pair.Value))
                    .Count(pair => pair.Key is not null);

            case YamlSequenceNode sequence:
                builder.Append('[');
                foreach (var item in sequence.Children) {
                    if (!WriteNode(item, builder)) {
                        return false;
                    }

                    builder.Append(',');
                }

                builder.Append(']');
                return true;

            case YamlScalarNode scalar:
                WriteString(builder, scalar.Value ?? string.Empty);
                return true;

            default:
                // 锚点/别名等无法可靠归一化的结构按“无法验证”处理，宁可阻止也不静默覆盖。
                return false;
        }
    }

    private static void WriteString(StringBuilder builder, string value) =>
        builder.Append(value.Length).Append(':').Append(value);

    private static string? ScalarValue(YamlNode node) => node is YamlScalarNode scalar ? scalar.Value : null;

    private static YamlNode? FindChild(YamlMappingNode map, string key) {
        foreach (var entry in map.Children) {
            if (ScalarValue(entry.Key) == key) {
                return entry.Value;
            }
        }

        return null;
    }

    private static void RemoveChild(YamlMappingNode map, string key) {
        var target = map.Children.Keys.FirstOrDefault(node => ScalarValue(node) == key);
        if (target is not null) {
            map.Children.Remove(target);
        }
    }
}
