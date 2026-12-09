namespace IntegrationHub.Core.BusinessCentral;

/// <summary>A failure talking to Business Central, with a message safe to show to the model.</summary>
public sealed class BusinessCentralException(string message, Exception? inner = null) : Exception(message, inner);
