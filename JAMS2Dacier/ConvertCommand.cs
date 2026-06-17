using System.Collections.ObjectModel;
using System.CommandLine;
using System.Text.Json;
using Dacier.Core;
using Dacier.Scheduler;
using YamlDotNet.Serialization;

namespace JAMS2Dacier;

internal class ConvertCommand : Command
{
    public ConvertCommand() : base("convert", "Converts JAMS XML definitions into Dacier YAML definitions")
    {
        var inputDirectoryArgument = new Argument<string>("input")
        {
            Arity = ArgumentArity.ExactlyOne,
            Description = "The path to the XML input files."
        };
        Arguments.Add(inputDirectoryArgument);

        var outputDirectoryArgument = new Argument<string>("output")
        {
            Arity = ArgumentArity.ExactlyOne,
            Description = "The path to the output YAML files."
        };
        Arguments.Add(outputDirectoryArgument);

        this.SetAction(parseResult => ConvertCommandAction(
            parseResult,
            parseResult.GetValue(inputDirectoryArgument),
            parseResult.GetValue(outputDirectoryArgument)));
    }

    public async Task ConvertCommandAction(
        ParseResult parseResult,
        string? inputDirectory,
        string? outputDirectory)
    {
        if (string.IsNullOrWhiteSpace(inputDirectory) || string.IsNullOrWhiteSpace(outputDirectory))
        {
            Console.WriteLine($"You must specify the input and output directories:");
            Console.WriteLine($"Usage: JAMS2Dacier convert <input directory> <output directory>");
            return;
        }

        //
        //  Create converters
        //
        int xmlFileCount = 0;
        int v7Jobs = 0;
        int v6Jobs = 0;
        var convertV7 = new ConvertV7();
        var convertV6 = new ConvertV6();
        convertV7.InitializeMethodMappings();

        //
        //  Grab all XML files and convert them
        //
        var fullInputPath = Path.GetFullPath(inputDirectory);
        var xmlFiles = Directory.GetFiles(fullInputPath, "*.xml", SearchOption.AllDirectories);
        foreach (var xmlFile in xmlFiles)
        {
            xmlFileCount++;
            var relPath = Path.GetRelativePath(inputDirectory, xmlFile);
            var outPath = Path.Combine(outputDirectory, Path.ChangeExtension(relPath, ".dacier.yaml"));
            Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);

            var doc = new System.Xml.XmlDocument();
            doc.Load(xmlFile);
            var jamsObjects = doc.DocumentElement;
            if (jamsObjects == null)
            {
                Console.WriteLine($"Warning: The file {xmlFile} did not contain a valid object");
                continue;
            }

            var objNode = jamsObjects.FirstChild;
            if (objNode == null)
            {
                Console.WriteLine($"Warning: The file {xmlFile} did not contain an object");
                continue;
            }

            if (jamsObjects.Name == "JAMSObjects")
            {
                convertV7.ConvertElement(objNode, relPath, outPath);
                v7Jobs++;
            }
            else if (jamsObjects.Name == "Jobs")
            {
                convertV6.ConvertElement(objNode, relPath, outPath);
                v6Jobs++;
            }
            else if (jamsObjects.Name == "Folders")
            {
                convertV6.ConvertElement(objNode, relPath, outPath);
            }
            else
            {
                Console.WriteLine($"Warning: The file {xmlFile} does not appear to be a valid JAMS export");
                continue;
            }
        }

        Console.WriteLine($"Examined {xmlFileCount} XML files.");

        if (v7Jobs > 0)
        {
            Console.WriteLine($"Converted {v7Jobs} V7 jobs.");
            convertV7.ReportMethodUsage();
        }

        if (v6Jobs > 0)
        {
            Console.WriteLine($"Converted {v6Jobs} V6 jobs.");
            convertV6.ReportMethodUsage();
        }
    }
}
