using WFAS.ToolsRegistry;

namespace WFAS.Calculations
{
    internal static class ToolsRegistryCatalog
    {
        internal static ToolRegistry Create()
        {
            return new ToolRegistry(new[]
            {
                new ToolDefinition("Basic", ToolKind.Stable),
                new ToolDefinition("Model", ToolKind.Stable),
                new ToolDefinition("Check", ToolKind.Stable),
                new ToolDefinition("Network", ToolKind.Stable),
                new ToolDefinition("Demand", ToolKind.Stable),
                new ToolDefinition("Smart", ToolKind.Stable),
                new ToolDefinition("Update", ToolKind.Service),
                new ToolDefinition("Developer", ToolKind.Retired)
            });
        }
    }
}
