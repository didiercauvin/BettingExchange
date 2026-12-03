var builder = DistributedApplication.CreateBuilder(args);

// SQL Server : on utilise l'instance locale existante (ConnectionStrings:Default dans appsettings.json de l'AppHost)
var db = builder.AddConnectionString("Default");

var api = builder.AddDotnetProject("api", "../BettingExchange.Api/BettingExchange.Api.csproj")
    .WithReference(db)
    .WithHttpHealthCheck("/health");

// Front Angular : npm run start (ng serve). Il joint l'API via le proxy de dev (proxy.conf.js),
// qui lit l'URL injectée par WithReference(api) (services__api__http__0).
builder.AddJavaScriptApp("web", "../betting-exchange-web", "start")
    .WithReference(api)
    .WaitFor(api)
    .WithHttpEndpoint(port: 4210, targetPort: 4210, isProxied: false)
    .WithExternalHttpEndpoints();

builder.Build().Run();
