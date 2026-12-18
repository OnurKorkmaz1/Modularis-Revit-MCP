using Autodesk.Revit.DB;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.IO;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>Creates a shared parameter (in the project's shared parameter file, or a temporary one) and binds it to categories.</summary>
public sealed class CreateSharedParameterTool : WriteToolBase<CreateSharedParameterArguments>
{
    public override string Id => McpProtocol.CreateSharedParameterToolId;
    public override string Description => McpProtocol.CreateSharedParameterDescription;
    protected override string Summary => "Shared parameter created and bound.";

    private const string Header = "# This is a Revit shared parameter file.\r\n# Do not edit manually.\r\n*META\tVERSION\tMINVERSION\r\nMETA\t2\t1\r\n*GROUP\tID\tNAME\r\n*PARAM\tGUID\tNAME\tDATATYPE\tDATACATEGORY\tGROUP\tVISIBLE\tDESCRIPTION\tUSERMODIFIABLE\tHIDEWHENNOVALUE\r\n";

    protected override object Apply(Document document, CreateSharedParameterArguments a)
    {
        if (string.IsNullOrWhiteSpace(a.Name)) throw new ToolException("INVALID_ARGUMENT", "name is required.");
        if (a.Categories == null || a.Categories.Count == 0) throw new ToolException("INVALID_ARGUMENT", "categories must list at least one category.");
        var spec = (a.DataType ?? "text").Trim().ToLowerInvariant() switch
        {
            "text" => SpecTypeId.String.Text,
            "integer" => SpecTypeId.Int.Integer,
            "number" => SpecTypeId.Number,
            "length" => SpecTypeId.Length,
            "area" => SpecTypeId.Area,
            "volume" => SpecTypeId.Volume,
            "yesno" => SpecTypeId.Boolean.YesNo,
            _ => throw new ToolException("INVALID_ARGUMENT", "dataType must be text, integer, number, length, area, volume or yesno.")
        };
        var categories = a.Categories.Select(ToolUtil.Category).ToList();
        if (a.DryRun) return new { name = a.Name, dataType = a.DataType ?? "text", categories = a.Categories, instance = a.Instance ?? true, note = "Nothing was written." };

        var app = document.Application;
        var path = app.SharedParametersFilename;
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            path = Path.Combine(Path.GetTempPath(), "Modularis_SharedParameters.txt");
            if (!File.Exists(path)) File.WriteAllText(path, Header);
            app.SharedParametersFilename = path;
        }
        var file = app.OpenSharedParameterFile() ?? throw new ToolException("SHARED_FILE_FAILED", "Revit could not open the shared parameter file: " + path);
        var groupName = string.IsNullOrWhiteSpace(a.GroupName) ? "Modularis" : a.GroupName!;
        var group = file.Groups.get_Item(groupName) ?? file.Groups.Create(groupName);
        var definition = group.Definitions.get_Item(a.Name) as ExternalDefinition;
        var created = false;
        if (definition == null)
        {
            var options = new ExternalDefinitionCreationOptions(a.Name, spec) { Visible = true, UserModifiable = true, Description = a.Description ?? string.Empty };
            definition = group.Definitions.Create(options) as ExternalDefinition;
            created = true;
        }
        if (definition == null) throw new ToolException("CREATE_FAILED", "Revit could not create the definition.");

        var set = app.Create.NewCategorySet();
        foreach (var category in categories)
        {
            var cat = document.Settings.Categories.get_Item(category) ?? throw new ToolException("INVALID_ARGUMENT", $"Category {category} is not in this project.");
            if (!cat.AllowsBoundParameters) throw new ToolException("INVALID_ARGUMENT", $"Category {cat.Name} does not accept project parameters.");
            set.Insert(cat);
        }
        Binding binding = (a.Instance ?? true) ? app.Create.NewInstanceBinding(set) : app.Create.NewTypeBinding(set);
        var bindings = document.ParameterBindings;
        var ok = bindings.Contains(definition) ? bindings.ReInsert(definition, binding, GroupTypeId.Data) : bindings.Insert(definition, binding, GroupTypeId.Data);
        if (!ok) throw new ToolException("BIND_FAILED", "Revit refused to bind the parameter.");
        return new { name = a.Name, created, guid = definition.GUID.ToString(), file = path, group = groupName, categories = a.Categories, instance = a.Instance ?? true };
    }
}
