namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>The services of a host an adapter is given when a test runs it without an engine: those the test names by their types.</summary>
internal sealed class ProofTestServices : IServiceProvider
{
    #region Constructors

    /// <summary>Makes the services.</summary>
    /// <param name="services">Each with the type it is asked for by.</param>
    public ProofTestServices(params (Type Type, object Service)[] services)
    {
        Services = services.ToDictionary(service => service.Type, service => service.Service);
    }

    #endregion

    #region IServiceProvider

    /// <inheritdoc />
    public object? GetService(Type serviceType)
    {
        return Services.GetValueOrDefault(serviceType);
    }

    #endregion

    #region Properties

    /// <summary>The services by their types.</summary>
    private Dictionary<Type, object> Services { get; }

    #endregion
}
