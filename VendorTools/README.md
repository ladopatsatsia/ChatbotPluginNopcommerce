`VendorTools/Generate-LicenseToken.ps1` lets you issue signed offline subscription tokens for the plugin.

Usage example:

```powershell
.\Generate-LicenseToken.ps1 `
  -CustomerName "Demo Store" `
  -StoreUrl "https://demo-store.com" `
  -InstallationGuid "paste-installation-guid-from-plugin" `
  -DurationDays 365 `
  -PlanName "Annual Subscription"
```

Paste the generated token into the plugin's `License Key` field and click `Validate License`.

Important:
- Keep the private key inside this script secret.
- Do not ship `VendorTools` to customers.
- If you rotate keys later, update the public key in the plugin validator and your private key in this script together.
