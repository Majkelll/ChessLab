using ChessLab.Web.Client.Accounts;
using ChessLab.Web.Client.Services;
using Microsoft.AspNetCore.Components.Infrastructure;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.Extensions.DependencyInjection;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.Services.AddAuthenticationStateDeserialization();
builder.Services.AddAuthorizationCore();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<GameClient>();
builder.Services.AddScoped<CurrentGameContext>();
builder.Services.AddSingleton<SignInProviders>();
RegisterPersistentComponentStateServiceCollectionExtensions.AddPersistentServiceRegistration<SignInProviders>(
    builder.Services, RenderMode.InteractiveWebAssembly);

await builder.Build().RunAsync();
