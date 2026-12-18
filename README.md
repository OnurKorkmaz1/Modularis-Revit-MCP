# Modularis Revit MCP

Revit 2025, 2026 ve 2027 için Windows eklentisi ve MCP stdio sunucusu.

## Mimari

```mermaid
flowchart LR
    client["MCP istemcisi<br/>Claude · Codex"] <-->|stdio| gateway["MCP sunucusu<br/>Revit Gateway"]
    gateway <-->|Named Pipe| plugin["Revit eklentisi<br/>Bridge"]
    plugin -->|ExternalEvent| tools["Araç paketleri<br/>Tools/Packs"]
    tools -->|çağırır| api["Revit API"]

    classDef component fill:#edeaff,stroke:#9673ed,color:#191638,stroke-width:1px
    class client,gateway,plugin,tools,api component
```

Revit eklentisi model işlemlerini `ExternalEvent` ile Revit’in ana iş parçacığında yürütür. Sonuç, aynı bağlantılar üzerinden MCP istemcisine döner.

## Kurulum

Git ve .NET SDK kurulu bir Windows bilgisayarda PowerShell açın. Revit pencerelerini kapatın. Kurulum betiği çalışan Modularis Revit Gateway süreçlerini durdurur ve eklentiyi geçerli kullanıcı için kurar.

```powershell
git clone https://github.com/OnurKorkmaz1/Modularis-Revit-MCP.git
cd Modularis-Revit-MCP
.\scripts\Build-RevitMcp.ps1 -Versions 2026
```

Sürüm numarasını kullandığınız Revit yılıyla değiştirin. Kurulumdan sonra Revit'i açın. MCP istemcisinde stdio komutu olarak eklentinin MCP klasöründeki Modularis.MCP.Revit.Gateway.exe dosyasının tam yolunu kullanın.

Araç açıklamaları için [araç paketlerine](src/Connectors/Revit/Plugin/Tools/Packs/README.md) bakın. Modeli değiştiren araçları önce bir kopyada deneyin.
