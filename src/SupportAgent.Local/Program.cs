using Azure.AI.Projects;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using SupportAgent.Core;

//Console.WriteLine(SupportCatalog.GetTicketStatus("NS-1042"));

string? endpoint = Environment.GetEnvironmentVariable("FOUNDRY_PROJECT_ENDPOINT");
string? deployment = Environment.GetEnvironmentVariable("AZURE_AI_MODEL_DEPLOYMENT_NAME");

if(string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(deployment))
{
    Console.WriteLine("Offline validation completed. Foundry is not configured.");
    return;
}

AIAgent agent = new AIProjectClient(
    new Uri(endpoint),
    new AzureCliCredential()).AsAIAgent(
    model: deployment,
    name: "EnterpriseSupportAgent",
    instructions: SupportInstructions.System,
    tools: [
        AIFunctionFactory.Create(
           SupportCatalog.GetTicketStatus
        )
    ]);

var response = await agent.RunAsync("What is the status of ticket NS-1042?");

Console.WriteLine($"Agent response: {response}");

Console.ReadLine();
