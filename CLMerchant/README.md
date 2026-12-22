# CL Merchant

自動深讀商客奇譚


## 編譯和檢查

在 Windows 安裝 .NET 10 SDK，配置 Dalamud API 15 開發用 DLL 路徑。於 CLMerchant 目錄執行：

```powershell
dotnet run --project tests/Tests.csproj
dotnet build src/CLMerchant.csproj -c Release -o ../out
```

測試只驗證規則。publish.ps1 為原倉庫發布腳本，需在倉庫根目錄使用，main 工作流程會推送發布檔。
