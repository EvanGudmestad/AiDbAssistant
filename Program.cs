using AiDbAssistant.Models;
using AiDbAssistant.Plugins;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;


namespace AiDbAssistant;

class Program
{
    static async Task Main(string[] args)
    {
        // Step 1: Load configuration (API key and connection string)
        var configuration = new ConfigurationBuilder()
            .AddJsonFile("appsettings.json")
            .Build();

        // Step 2: Create database context
        var connectionString = configuration.GetConnectionString("AdventureWorksSales")!;
        var options = new DbContextOptionsBuilder<AdventureWorksContext>()
            .UseSqlServer(connectionString)
            .Options;
        var dbContext = new AdventureWorksContext(options);

        // Step 3: Create Semantic Kernel with OpenAI
        var apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY")
            ?? throw new InvalidOperationException("Please set the OPENAI_API_KEY environment variable.");
        var modelId = "gpt-4o";

        var kernel = Kernel.CreateBuilder()
            .AddOpenAIChatCompletion(modelId, apiKey)
            .Build();

        // Step 4: Add our database plugin
        kernel.Plugins.AddFromObject(new AdventureWorksQueryPlugin(dbContext));

        // Step 5: Get chat service for conversations
        var chatService = kernel.GetRequiredService<IChatCompletionService>();

        // Welcome message
        Console.WriteLine("AdventureWorks Database AI Assistant");
        Console.WriteLine("Ask me questions about the database in plain English!");
        Console.WriteLine("Try: 'What were the total sales in 2011?'");
        Console.WriteLine("Type 'quit' to exit\n");

        //Main Chat Loop
        while (true)
        {
            Console.Write("You: ");
            var question = Console.ReadLine();

            if (string.IsNullOrEmpty(question) || question.ToLower() == "quit")
                break;

            try
            {
                var answer = await GetAnswer(chatService, kernel, question);
                Console.WriteLine($"AI: {answer}\n");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error: {ex.Message}\n");
            }
        }
        Console.WriteLine("Goodbye! 👋");
    }

    static async Task<string> GetAnswer(IChatCompletionService chatService, Kernel kernel, string question)
    {
        // Create conversation history
        var chat = new ChatHistory();

        // Add system instructions
        chat.AddSystemMessage(@"
        You are a helpful AI assistant that can answer questions about the AdventureWorks sales database.
        When users ask questions, generate appropriate SQL queries to get the data they need.
        Always be friendly and explain your answers clearly.
        ");

        // Add user question
        chat.AddUserMessage(question);

        // Configure AI to automatically use our database functions
        var settings = new OpenAIPromptExecutionSettings
        {
            ToolCallBehavior = ToolCallBehavior.AutoInvokeKernelFunctions, //plug-in calls
            Temperature = 0.1 // Keep responses focused
        };

        var result = await chatService.GetChatMessageContentAsync(chat,settings,kernel);
        return result.Content ?? "I couldn't understand your question. Please try rephrasing it.";
    }
}
