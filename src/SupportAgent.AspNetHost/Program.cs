using Azure.AI.Projects;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Hosting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.AI;
using SupportAgent.Core;
using System.Linq.Expressions;
using System.Threading.RateLimiting;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

string projectEndpoint = builder.Configuration["FOUNDRY_PROJECT_ENDPOINT"] 
                        ?? throw new InvalidOperationException("FOUNDRY_PROJECT_ENDPOINT is required.");
string modelDeployment = builder.Configuration["AZURE_AI_MODEL_DEPLOYMENT_NAME"]
                        ?? throw new InvalidOperationException("AZURE_AI_MODEL_DEPLOYMENT_NAME is required.");

var hostedAgent = builder.AddAIAgent("EnterpriseSupportAgent", (_, _) =>
new AIProjectClient(
    new Uri(projectEndpoint),
    new AzureCliCredential())
    .AsAIAgent(
            model: modelDeployment,
            name: "EnterpriseSupportAgent",
            instructions: SupportInstructions.System,
            tools: [
                AIFunctionFactory.Create(
                   SupportCatalog.GetTicketStatus
                )
            ]));
builder.AddOpenAIResponses();

string tenantId = builder.Configuration["Auth:TenantId"]
                ?? throw new InvalidOperationException("Auth:TenantId is required.");
string audience = builder.Configuration["Auth:Audience"]
                ?? throw new InvalidOperationException("Auth:Audience is required.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = $"https://login.microsoftonline.com/{tenantId}/v2.0";
        options.Audience = audience;
        options.MapInboundClaims = false;
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy("SupportAgentAccess", policy =>
    {
        policy.RequireAuthenticatedUser();
        //policy.RequireAssertion(context =>
       // {
        //    string scopes = context.User.FindFirst("scp")?.Value ?? "";
        //    return scopes.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains("SupportAgent.Invoke");
       // }
      //  );
    });
builder.Services.AddHttpContextAccessor();
builder.Services.UseClaimsBasedAgentIsolation(new() { ClaimType = "sub" });

builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 64 * 1024; // 10 KB
});
//builder.Services.AddRateLimiter(options =>
//{
//    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
//    options.AddPolicy("agent-per-caller", 
//        context => RateLimitPartition.GetFixedWindowLimiter(
//            context.User.FindFirst("sub")?.Value ?? "unauthenticated", 
//            _ => new FixedWindowRateLimiterOptions  
//            { 
//                PermitLimit = 10,
//                Window = TimeSpan.FromMinutes(1),
//                QueueLimit = 0,
//                AutoReplenishment = true
//            })); 
//});

WebApplication app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
//app.UseRateLimiter();
app.MapOpenAIResponses(hostedAgent)
    .RequireAuthorization("SupportAgentAccess")
    .RequireRateLimiting("agent-per-caller");
app.Run();