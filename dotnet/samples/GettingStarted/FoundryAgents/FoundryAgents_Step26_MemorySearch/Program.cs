// Copyright (c) Microsoft. All rights reserved.

// This sample demonstrates how to use the Memory Search Tool with AI Agents.
// The Memory Search Tool enables agents to recall information from previous conversations,
// supporting user profile persistence and chat summaries across sessions.
// It shows how to create a memory store, populate it, create an agent with memory search,
// and verify the agent can recall previously stored information.

using Azure.AI.Projects;
using Azure.AI.Projects.OpenAI;
using Azure.Identity;
using Microsoft.Agents.AI;

string endpoint = Environment.GetEnvironmentVariable("AZURE_FOUNDRY_PROJECT_ENDPOINT") ?? throw new InvalidOperationException("AZURE_FOUNDRY_PROJECT_ENDPOINT is not set.");
string deploymentName = Environment.GetEnvironmentVariable("AZURE_FOUNDRY_PROJECT_DEPLOYMENT_NAME") ?? "gpt-4o-mini";
string embeddingDeploymentName = Environment.GetEnvironmentVariable("AZURE_AI_EMBEDDING_MODEL_DEPLOYMENT_NAME") ?? throw new InvalidOperationException("AZURE_AI_EMBEDDING_MODEL_DEPLOYMENT_NAME is not set.");

const string MemoryStoreName = "agent-framework-memory-search-sample";

const string AgentInstructions = """
    You are a helpful assistant that remembers past conversations.
    Use the memory search tool to recall relevant information from previous interactions.
    When a user shares personal details or preferences, remember them for future conversations.
    """;

const string AgentName = "MemorySearchAgent";

// Scope identifies the user or context for memory isolation.
// Using a unique user identifier ensures memories are private to that user.
string userScope = $"user_{Environment.MachineName}";

// Get a client to create/retrieve/delete server side agents with Azure Foundry Agents.
AIProjectClient aiProjectClient = new(new Uri(endpoint), new DefaultAzureCredential());

// Step 1: Create a memory store with user profile and chat summary enabled
MemoryStoreDefaultDefinition memoryStoreDefinition = new(
    chatModel: deploymentName,
    embeddingModel: embeddingDeploymentName);
memoryStoreDefinition.Options = new(userProfileEnabled: true, chatSummaryEnabled: true);

MemoryStore memoryStore = await aiProjectClient.MemoryStores.CreateMemoryStoreAsync(
    name: MemoryStoreName,
    definition: memoryStoreDefinition,
    description: "Memory store for Agent Framework memory search sample.");
Console.WriteLine($"Memory store created: {memoryStore.Name} ({memoryStore.Id})");

// Step 2: Create the Memory Search tool configuration
MemorySearchTool memorySearchTool = new(memoryStoreName: memoryStore.Name, scope: userScope)
{
    UpdateDelay = 1,
};

// Step 3: Create the agent with Memory Search tool
PromptAgentDefinition agentDefinition = new(model: deploymentName)
{
    Instructions = AgentInstructions,
};
agentDefinition.Tools.Add(memorySearchTool);

AIAgent agent = await aiProjectClient.CreateAIAgentAsync(
    name: AgentName,
    creationOptions: new AgentVersionCreationOptions(agentDefinition));

Console.WriteLine("Agent created with Memory Search tool. Starting conversation...\n");

// Step 4: First conversation - share some personal information
Console.WriteLine("User: My name is Alice and I love programming in C#.");
AgentResponse response1 = await agent.RunAsync("My name is Alice and I love programming in C#.");
Console.WriteLine($"Agent: {response1.Messages.LastOrDefault()?.Text}\n");

// Wait for memories to be indexed
Console.WriteLine("Waiting for memories to be indexed...");
await Task.Delay(5000);

// Step 5: Second conversation - test if the agent remembers
Console.WriteLine("User: What's my name and what programming language do I prefer?");
AgentResponse response2 = await agent.RunAsync("What's my name and what programming language do I prefer?");
Console.WriteLine($"Agent: {response2.Messages.LastOrDefault()?.Text}\n");

// Step 6: Inspect memory search results if available in raw response items
foreach (var message in response2.Messages)
{
    if (message.RawRepresentation is AgentResponseItem agentResponseItem &&
        agentResponseItem is MemorySearchToolCallResponseItem memorySearchResult)
    {
        Console.WriteLine($"Memory Search Status: {memorySearchResult.Status}");
        Console.WriteLine($"Memory Search Results Count: {memorySearchResult.Results.Count}");

        foreach (var result in memorySearchResult.Results)
        {
            var memoryItem = result.MemoryItem;
            Console.WriteLine($"  - Memory ID: {memoryItem.MemoryId}");
            Console.WriteLine($"    Scope: {memoryItem.Scope}");
            Console.WriteLine($"    Content: {memoryItem.Content}");
            Console.WriteLine($"    Updated: {memoryItem.UpdatedAt}");
        }
    }
}

// Cleanup: Delete the agent and memory store
Console.WriteLine("\nCleaning up...");
await aiProjectClient.Agents.DeleteAgentAsync(agent.Name);
Console.WriteLine("Agent deleted.");

await aiProjectClient.MemoryStores.DeleteMemoryStoreAsync(name: memoryStore.Name);
Console.WriteLine("Memory store deleted.");
