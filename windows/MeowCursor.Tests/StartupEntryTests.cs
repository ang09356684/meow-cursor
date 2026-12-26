using Microsoft.Win32;

namespace MeowCursor.Tests;

/// <summary>Uses a place of its own in the registry, never the real list of programs that start with Windows.</summary>
public sealed class StartupEntryTests : IDisposable
{
    private const string Program = @"D:\Meow Cursor\MeowCursor.exe";

    private readonly string place = $@"Software\MeowCursor.Tests\{Guid.NewGuid():N}";
    private readonly RegistryKey root;

    public StartupEntryTests() => root = Registry.CurrentUser.CreateSubKey(place);

    public void Dispose()
    {
        root.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(place);
    }

    private StartupEntry Entry(string program = Program, bool isInstalled = true) => new(program, root, isInstalled);

    private string? Listed()
    {
        using var list = root.OpenSubKey(StartupEntry.RunList);
        return list?.GetValue(StartupEntry.Name) as string;
    }

    /// <summary>What the task manager does. 3 is off, 2 is on.</summary>
    private void SwitchInTaskManager(byte state)
    {
        using var approved = root.CreateSubKey(StartupEntry.ApprovedList);
        approved.SetValue(StartupEntry.Name, new byte[] { state, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 });
    }

    [Fact]
    public void Starts_with_Windows_from_the_first_time_on()
    {
        Assert.False(Entry().IsOn);
        Entry().Agree(wanted: true);
        Assert.True(Entry().IsOn);
        Assert.Equal($"\"{Program}\" {StartupEntry.Flag}", Listed());   // the folder has a space in it
    }

    [Fact]
    public void Stays_off_once_the_user_switched_it_off()
    {
        Entry().Agree(wanted: true);
        Assert.True(Entry().TrySet(false));
        Entry().Agree(wanted: false);
        Assert.False(Entry().IsOn);
        Assert.Null(Listed());
    }

    [Fact]
    public void Follows_the_folder_when_it_is_moved()
    {
        Entry(@"C:\old\MeowCursor.exe").Agree(wanted: true);
        Entry().Agree(wanted: true);
        Assert.Contains(Program, Listed());
    }

    [Fact]
    public void Respects_the_task_manager_until_the_user_uses_the_switch()
    {
        Entry().Agree(wanted: true);
        SwitchInTaskManager(3);
        Entry().Agree(wanted: true);
        Assert.False(Entry().IsOn);
        Assert.True(Entry().TrySet(true));
        Assert.True(Entry().IsOn);
        SwitchInTaskManager(2);
        Assert.True(Entry().IsOn);
    }

    [Fact]
    public void A_copy_of_a_developer_does_not_add_itself()
    {
        Entry(isInstalled: false).Agree(wanted: true);
        Assert.Null(Listed());
        Assert.True(Entry(isInstalled: false).TrySet(true));   // but the switch works
        Assert.NotNull(Listed());
    }

    [Fact]
    public void Windows_tells_the_program_that_nobody_opened_it()
    {
        Assert.True(TestOptions.Parse([StartupEntry.Flag]).Options.AtSignIn);
        Assert.False(TestOptions.Parse([]).Options.AtSignIn);
        Assert.Empty(TestOptions.Parse([StartupEntry.Flag]).Files);
    }
}
