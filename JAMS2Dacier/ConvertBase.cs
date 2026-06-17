using System.Text.Json;
using YamlDotNet.Serialization;

namespace JAMS2Dacier;

internal class ConvertBase
{
    public static Dictionary<string, MethodMap> MethodMappings { get; } = new(StringComparer.OrdinalIgnoreCase);
    public static YamlDotNet.Serialization.ISerializer YamlSerializer { get; private set; }

    static ConvertBase()
    {
        YamlSerializer = new SerializerBuilder()
            .WithNamingConvention(YamlDotNet.Serialization.NamingConventions.CamelCaseNamingConvention.Instance)
            .ConfigureDefaultValuesHandling(DefaultValuesHandling.OmitNull | DefaultValuesHandling.OmitDefaults | DefaultValuesHandling.OmitEmptyCollections)
            .Build();
    }

    public void InitializeMethodMappings()
    {
        //
        //  Read the method mapping configuration
        //
        string mappingPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "method-mapping.json");
        if (!File.Exists(mappingPath))
        {
            Console.WriteLine($"Method mapping config not found: {mappingPath}");
            return;
        }
        using var methodMappingJson = System.Text.Json.JsonDocument.Parse(File.ReadAllText(mappingPath));
        foreach (var element in methodMappingJson.RootElement.EnumerateArray())
        {
            var methodMap = JsonSerializer.Deserialize<MethodMap>(element.GetRawText());
            if ((methodMap != null) && (!string.IsNullOrWhiteSpace(methodMap.MethodName)))
            {
                ConvertBase.MethodMappings[methodMap.MethodName] = methodMap;
            }
        }
    }

    public void SupportedMethod(string methodName)
    {
        SupportedMethodCounts.TryAdd(methodName, 0);
        SupportedMethodCounts[methodName]++;
    }
    private Dictionary<string, int> SupportedMethodCounts = new(StringComparer.OrdinalIgnoreCase);

    public void UnsupportedMethod(string methodName)
    {
        UnsupportedMethodCounts.TryAdd(methodName, 0);
        UnsupportedMethodCounts[methodName]++;
    }
    private Dictionary<string, int> UnsupportedMethodCounts = new(StringComparer.OrdinalIgnoreCase);

    public void ReportMethodUsage()
    {
        int supportedCount = 0;
        int unsupportedCount = 0;

        Console.WriteLine("Supported Methods:");
        foreach (var kvp in SupportedMethodCounts.OrderBy(kvp => kvp.Key))
        {
            Console.WriteLine($"  {kvp.Key}: {kvp.Value}");
            supportedCount += kvp.Value;
        }
        Console.WriteLine("Unsupported Methods:");
        foreach (var kvp in UnsupportedMethodCounts.OrderBy(kvp => kvp.Key))
        {
            Console.WriteLine($"  {kvp.Key}: {kvp.Value}");
            unsupportedCount += kvp.Value;
        }
        Console.WriteLine($"Total Supported Methods: {supportedCount}");
        Console.WriteLine($"Total Unsupported Methods: {unsupportedCount}");
    }
}
