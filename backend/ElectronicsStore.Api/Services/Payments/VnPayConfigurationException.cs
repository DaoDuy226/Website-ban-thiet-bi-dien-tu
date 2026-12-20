namespace ElectronicsStore.Api.Services.Payments;

public sealed class VnPayConfigurationException(string message)
    : InvalidOperationException(message);
