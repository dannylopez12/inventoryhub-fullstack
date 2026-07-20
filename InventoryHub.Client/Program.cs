using InventoryHub.Client;
using InventoryHub.Client.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// La URL del back-end viene de configuración, no incrustada en el código:
// así el mismo build sirve para desarrollo y producción.
var apiBaseUrl = builder.Configuration["ApiBaseUrl"] ?? "http://localhost:5001/";

builder.Services.AddHttpClient<ProductApiClient>(client =>
{
    client.BaseAddress = new Uri(apiBaseUrl);
    client.Timeout = TimeSpan.FromSeconds(15);
});

await builder.Build().RunAsync();
