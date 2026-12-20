using Huddle.Modules;

namespace Huddle.UnitTests;

public sealed class ModulesAssemblyTests
{
    [Fact]
    public void Names_include_the_phase_one_module_boundaries()
    {
        Assert.Contains("Identity", ModulesAssembly.Names);
        Assert.Contains("Guests", ModulesAssembly.Names);
        Assert.Contains("Rooms", ModulesAssembly.Names);
        Assert.Contains("Presence", ModulesAssembly.Names);
        Assert.Contains("Chat", ModulesAssembly.Names);
        Assert.Contains("Matchmaking", ModulesAssembly.Names);
        Assert.Contains("Activities", ModulesAssembly.Names);
        Assert.Contains("Moderation", ModulesAssembly.Names);
    }
}
