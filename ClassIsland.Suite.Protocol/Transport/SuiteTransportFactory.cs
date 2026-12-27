namespace ClassIsland.Suite.Protocol.Transport;

public static class SuiteTransportFactory
{
    public static ISuiteServerTransport CreateServer(string? endpointOverride = null)
    {
        if (OperatingSystem.IsWindows())
        {
            return new WindowsNamedPipeSuiteServerTransport(endpointOverride);
        }

        return new UnixSocketSuiteServerTransport(endpointOverride);
    }

    public static ISuiteClientTransport CreateClient(string? endpointOverride = null)
    {
        if (OperatingSystem.IsWindows())
        {
            return new WindowsNamedPipeSuiteClientTransport(endpointOverride);
        }

        return new UnixSocketSuiteClientTransport(endpointOverride);
    }
}
