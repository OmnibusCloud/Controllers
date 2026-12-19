namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// Where an archive's bytes may come from: the hosts by their full names, over HTTPS on its own
/// port, without a user in the address. The pinned address and every redirect are held to it before
/// a request is made, so a redirect elsewhere is refused and never followed. The archive's pinned
/// SHA-256 decides about the bytes; this decides whom the machine talks to.
/// </summary>
internal sealed class ProofProfileOrigins
{
    #region Fields

    private readonly HashSet<string> m_hosts;

    #endregion

    #region Constructors

    /// <summary>
    /// Names the hosts.
    /// </summary>
    /// <param name="hosts">The hosts, by their full names.</param>
    /// <param name="loopback">Whether plain HTTP to this machine's own loopback address is taken too: for a server beside the caller, never for a node.</param>
    /// <exception cref="ArgumentNullException">The hosts are null.</exception>
    public ProofProfileOrigins(IEnumerable<string> hosts, bool loopback = false)
    {
        ArgumentNullException.ThrowIfNull(hosts);

        m_hosts = new HashSet<string>(hosts, StringComparer.OrdinalIgnoreCase);
        Loopback = loopback;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Holds an address to the hosts.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <returns>Why it is refused, in words; null when it is taken.</returns>
    public string? Refusal(Uri address)
    {
        ArgumentNullException.ThrowIfNull(address);

        if (!address.IsAbsoluteUri)
            return "it is no full address";

        if (address.UserInfo.Length > 0)
            return "it names a user";

        if (Loopback && address.Scheme == Uri.UriSchemeHttp && address.IsLoopback)
            return null;

        if (address.Scheme != Uri.UriSchemeHttps)
            return $"it is {address.Scheme}, not https";

        if (!address.IsDefaultPort)
            return $"it names the port {address.Port}";

        return m_hosts.Contains(address.IdnHost) ? null : $"the host {address.IdnHost} is not one the archive comes from";
    }

    #endregion

    #region Properties

    /// <summary>
    /// The release downloads of GitHub: the site, and the hosts it redirects a download of a
    /// release's file to.
    /// </summary>
    public static ProofProfileOrigins GitHub { get; } = new(["github.com", "release-assets.githubusercontent.com", "objects.githubusercontent.com"]);

    /// <summary>Whether plain HTTP to the loopback address is taken too.</summary>
    public bool Loopback { get; }

    #endregion
}
