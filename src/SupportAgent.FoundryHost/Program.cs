using Azure.AI.Projects;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Foundry.Hosting;
using Microsoft.Extensions.AI;
using SupportAgent.Core;

string endpoint = Environment.GetEnvironmentVariable("FOUNDRY_PROJECT_ENDPOINT")  
    ?? throw new InvalidOperationException("FOUNDRY_PROJECT_ENDPOINT is required."); 
string deployment = Environment.GetEnvironmentVariable("AZURE_AI_MODEL_DEPLOYMENT_NAME") 
    ?? throw new InvalidOperationException("AZURE_AI_MODEL_DEPLOYMENT_NAME is required.");

if (!Uri.TryCreate(endpoint,UriKind.Absolute, out Uri? projectUri) || projectUri.Scheme != Uri.UriSchemeHttps) 
{ 
    throw new InvalidOperationException("A valid HTTPS Foundry project endpoint is  required.");
}

AIAgent agent = new AIProjectClient(
    projectUri,
    new DefaultAzureCredential())
    .AsAIAgent(
        model: deployment,
        name: "EnterpriseSupportAgent",
        instructions: SupportInstructions.System,
        tools: [
            AIFunctionFactory.Create(
                SupportCatalog.GetTicketStatus
            )
        ]
    );

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.Services.AddFoundryResponses(agent);

WebApplication app = builder.Build();
app.MapFoundryResponses();
app.Run();
