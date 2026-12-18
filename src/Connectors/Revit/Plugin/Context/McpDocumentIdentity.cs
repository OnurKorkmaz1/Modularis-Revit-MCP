using Autodesk.Revit.DB;
using System.Security.Cryptography;
using System.Text;

namespace Modularis.Revit.Mcp.Context;

public static class McpDocumentIdentity
{
    public static string Create(Document document)
    {
        var identity = string.IsNullOrWhiteSpace(document.PathName)
            ? $"unsaved|{document.Title}|{document.IsFamilyDocument}"
            : $"saved|{document.PathName}";
        return "doc-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)))[..24].ToLowerInvariant();
    }
}
