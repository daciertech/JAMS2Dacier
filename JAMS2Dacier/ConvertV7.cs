using System.Xml;
using Dacier.Scheduler;

namespace JAMS2Dacier;

internal class ConvertV7 : ConvertBase
{
    public void ConvertElement(
        XmlNode objNode,
        string relPath,
        string outPath)
    {
        var ns = new XmlNamespaceManager(objNode.OwnerDocument!.NameTable);
        ns.AddNamespace("j", "http://jams.mvpsi.com/v1");

        if (objNode.Name == "folder")
        {
            // Folder handling
            var folderWrapper = new YamlWrapper<Folder>();
            folderWrapper.Kind = "folder";
            folderWrapper.Metadata.Name = objNode.Attributes?["name"]?.Value ?? "(unknown)";
            folderWrapper.Metadata.Description = objNode.SelectSingleNode("j:description", ns)?.InnerText ?? string.Empty;
            var tagList = objNode.Attributes?["tags"]?.Value?.Split(',').Select(t => t.Trim()).Where(t => !string.IsNullOrEmpty(t)).ToList();
            ConvertParametersToVariables(objNode, folderWrapper.Spec, ns);
            using var writer = new StreamWriter(outPath);
            YamlSerializer.Serialize(writer, folderWrapper);
        }
        else if (objNode.Name == "job")
        {
            var methodAttr = objNode.Attributes?["method"]?.Value;
            var jobName = objNode.Attributes?["name"]?.Value ?? "(unknown)";
            if (string.IsNullOrEmpty(methodAttr) || !MethodMappings.TryGetValue(methodAttr, out var methodMap))
            {
                Console.WriteLine($"Warning: Method '{methodAttr}' not found for job '{jobName}' in {relPath}");
                UnsupportedMethod(methodAttr ?? "--null--");
                return;
            }
            if (string.IsNullOrWhiteSpace(methodMap.TypeName))
            {
                Console.WriteLine($"Warning: Method '{methodAttr}' is missing the TypeName for job '{jobName}' in {relPath}");
                return;
            }

            SupportedMethod(methodAttr);
            var type = Type.GetType(methodMap.TypeName);
            if (type == null)
            {
                Console.WriteLine($"Warning: Dacier type '{methodMap.TypeName}' not found for method '{methodAttr}' in job '{jobName}'");
                return;
            }
            var wrapperType = typeof(YamlWrapper<>).MakeGenericType(type);
            var jobObj = Activator.CreateInstance(wrapperType);
            if (jobObj == null)
            {
                Console.WriteLine($"Warning: Unable to create an instance of '{methodMap.TypeName}' for method '{methodAttr}' in job '{jobName}'");
                return;
            }
            if (type.GetCustomAttributes(typeof(YamlKindAttribute), false).FirstOrDefault() is YamlKindAttribute yamlKind)
            {
                dynamic jobWrapper = jobObj;
                jobWrapper.Kind = yamlKind.KindName;
                jobWrapper.Metadata.Name = jobName;
                jobWrapper.Metadata.Description = objNode.SelectSingleNode("j:description", ns)?.InnerText ?? string.Empty;

                switch (yamlKind.KindName)
                {
                    case "cli":
                        ConvertCliJob(methodMap, objNode, jobWrapper.Spec, ns);
                        break;
                    default:
                        Console.WriteLine($"Warning: The kind: '{yamlKind.KindName}' is not supported for method '{methodAttr}' in job '{jobName}'");
                        break;
                }
                ConvertParametersToVariables(objNode, jobObj, ns);
                using var writer = new StreamWriter(outPath);
                YamlSerializer.Serialize(writer, jobObj);
            }
            else
            {
                Console.WriteLine($"Warning: Type '{methodMap.TypeName}' does not have a YamlKindAttribute for method '{methodAttr}' in job '{jobName}'");
            }
        }
    }
    private static void ConvertCliJob(MethodMap methodMap, System.Xml.XmlNode xmlNode, Dacier.CliJobs.CliJob jobObj, XmlNamespaceManager ns)
    {
        jobObj.Shell = methodMap.Shell ?? string.Empty;
        jobObj.Script = "";
        jobObj.Script = xmlNode.SelectSingleNode("j:source", ns)?.InnerText ?? string.Empty;
        jobObj.Result = "";
        foreach (var arg in methodMap.args ?? Array.Empty<string>())
        {
            jobObj.Arguments.Add(arg);
        }
    }


    /// <summary>
    /// Convert Parameters to Variables.
    /// </summary>
    /// <param name="xmlNode"></param>
    /// <param name="target"></param>
    /// <param name="ns"></param>
    private static void ConvertParametersToVariables(System.Xml.XmlNode xmlNode, object target, XmlNamespaceManager ns)
    {
        var paramsNode = xmlNode.SelectSingleNode("j:parameters", ns);
        if (paramsNode == null) return;

        var variablesProp = target as ISupportVariables;
        if (variablesProp == null) return;

        foreach (System.Xml.XmlNode param in paramsNode.ChildNodes)
        {
            if (param.NodeType != System.Xml.XmlNodeType.Element) continue;

            var inherited = bool.Parse(param.Attributes?["inherited"]?.Value ?? "False");
            if (inherited) continue;

            var varObj = new VariableDefinition();
            varObj.VariableName = param.Attributes?["name"]?.Value ?? "unknown";
            switch (param.Attributes?["dataType"]?.Value ?? "Unspecified")
            {
                case "Date":
                    varObj.DataType = DataType.DateTime;
                    break;
                case "int":
                case "integer":
                    varObj.DataType = DataType.Int;
                    break;
                case "bool":
                case "boolean":
                    varObj.DataType = DataType.Boolean;
                    break;
                default:
                    varObj.DataType = DataType.String;
                    break;
            }
            varObj.MaximumLength = int.Parse(param.Attributes?["length"]?.Value ?? "0");

            foreach (var property in param.SelectSingleNode("j:properties", ns)?.ChildNodes.OfType<System.Xml.XmlElement>() ?? Enumerable.Empty<System.Xml.XmlElement>())
            {
                //Console.WriteLine($"Found property for parameter '{varObj.VariableName}': {property.Name} = {property.Value}");
                var propName = property.Name;
                var propValue = property.Value;
            }

            variablesProp.VariableDefinitions.Add(varObj);
        }
    }
}
