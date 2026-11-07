namespace NetWatch.Contracts.Hosting;

public static class LaunchOptions
{
    public static LaunchRole Parse(string[] arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        if (arguments.Length == 0) return LaunchRole.Desktop;
        if (arguments.Length != 1) throw new ArgumentException("Select exactly one execution role.", nameof(arguments));
        return arguments[0] switch
        {
            "--background" => LaunchRole.Background,
            "--service" => LaunchRole.Service,
            "--install" => LaunchRole.Install,
            "--uninstall" => LaunchRole.Uninstall,
            "--upgrade" => LaunchRole.Upgrade,
            "--repair" => LaunchRole.Repair,
            "--status" => LaunchRole.Status,
            "--probe-runtime" => LaunchRole.RuntimeProbe,
            _ => throw new ArgumentException("Unknown execution role.", nameof(arguments))
        };
    }
}
