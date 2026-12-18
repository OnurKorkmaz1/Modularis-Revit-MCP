namespace Modularis.Revit.Mcp.Gateway.Tools;

/// <summary>
/// Araç çıktı şeması olarak duyurulan sade tip. Gerçek çıktı <c>BridgeResponse</c> olarak aynen döner
/// (structuredContent değişmez); yalnızca tools/list içinde her araca kopyalanan şema küçülür.
/// Tam <c>BridgeResponse</c> şeması (yürütme planı, doğrulama vb.) her araçta ~360 token tutuyordu.
/// </summary>
public sealed class BridgeResponseSchema
{
    public bool Success { get; set; }
    public string Tool { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;

    /// <summary>Araca özgü sonuç verisi.</summary>
    public object? Data { get; set; }
}
