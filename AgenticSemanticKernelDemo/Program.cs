using System.ComponentModel;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;

Console.WriteLine("=== AI Drone Agent (ministral-3:3b) ===\n");

// -------------------------------
// Kernel + Ollama setup
// -------------------------------
var builder = Kernel.CreateBuilder();

builder.AddOpenAIChatCompletion(
    modelId: "ministral-3:3b",
    apiKey:"ollama",
    endpoint: new Uri("http://localhost:11434/v1")
);

var kernel = builder.Build();

// Register drone tools
kernel.ImportPluginFromObject(new DroneTools(), "drone");

var chat = kernel.GetRequiredService<IChatCompletionService>();

var history = new ChatHistory("""
                              You are a drone control agent.

                              Rules:
                              - You MUST use tools to act.
                              - You may ONLY use the available tools.
                              - Call ONE tool at a time.
                              - Never explain your reasoning.
                              - When the mission is fully completed, respond with DONE.
                              """);


// -------------------------------
// User mission
// -------------------------------
const string mission = "Fly to the nearest open field, scan the area, then fly home";
Console.WriteLine($"{mission}\n");

history.AddUserMessage(mission);

// -------------------------------
// Agent loop
// -------------------------------
const int maxSteps = 10;
var step = 0;



while (true)
{
    if (step++ >= maxSteps)
    {
        Console.WriteLine("\nAborted: too many steps");
        break;
    }

    // Use existing API overload (no ChatCompletionSettings type) and pass kernel by name
    var responses = await chat.GetChatMessageContentsAsync(history, new OpenAIPromptExecutionSettings
    {
        FunctionChoiceBehavior = FunctionChoiceBehavior.Auto(),
        Temperature = 0.1f
    }, kernel: kernel);
    var response = responses is { Count: > 0 } ? responses[0] : null;

    if (response is null)
    {
        Console.WriteLine("\nNo response from AI service");
        break;
    }
    
    if (!string.IsNullOrWhiteSpace(response.Content))
    {
        Console.WriteLine($"\n[AI] {response.Content}");
    }

    if (response.Content?.Contains("Done", StringComparison.OrdinalIgnoreCase) == true)
    {
        Console.WriteLine("\nMission completed");
        break;
    }
}

Console.WriteLine("\nPress any key to exit...");
Console.ReadKey();

// =======================================================
// Drone tools (SIMULATED)
// =======================================================
public class DroneTools
{
    [KernelFunction("find_coordinates")]
    [Description("Retrieves the GPS coordinates for a specific named location. Returns a string formatted as 'lat=..., lng=...'")]
    public string FindCoordinates(
        [Description("The name of the destination (e.g., 'open field', 'home')")]
        string location)
    {
        Console.WriteLine($"[TOOL] Finding coordinates for '{location}'");

        return location.ToLower() switch
        {
            "open field" => "lat=32.100, lng=34.800",
            "home" => "lat=32.085, lng=34.781",
            _ => "lat=0, lng=0"
        };
    }

    [KernelFunction("fly_to")]
    public string FlyTo(string coordinates, int altitude = 30)
    {
        if (!IsSafeAltitude(altitude))
            return "ALTITUDE_NOT_SAFE";

        Console.WriteLine($"[DRONE] Flying to {coordinates} at {altitude} meters");
        return "ARRIVED";
    }

    [KernelFunction("scan_area")]
    public string ScanArea()
    {
        Console.WriteLine("[DRONE] Scanning area...");
        return "AREA_CLEAR";
    }

    [KernelFunction("return_home")]
    public string ReturnHome()
    {
        Console.WriteLine("[DRONE] Returning home...");
        return "HOME_REACHED";
    }

    [KernelFunction("finish_mission")]
    public string FinishMission()
    {
        return "DONE";
    }

    // -------------------------------
    // Safety guard
    // -------------------------------
    private bool IsSafeAltitude(int altitude)
    {
        return altitude is > 0 and <= 50;
    }
}
