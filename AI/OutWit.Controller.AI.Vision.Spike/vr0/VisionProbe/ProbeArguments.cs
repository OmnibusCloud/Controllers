namespace OutWit.Controller.AI.Vision.Spike;

/// <summary>
/// "--name value" arguments; a name may be given more than once.
/// </summary>
internal sealed class ProbeArguments
{
    #region Fields

    private readonly string[] m_args;

    #endregion

    #region Constructors

    public ProbeArguments(string[] args)
    {
        m_args = args;
    }

    #endregion

    #region Functions

    public IReadOnlyList<string> All(string name)
    {
        var values = new List<string>();
        for (var i = 0; i < m_args.Length - 1; i++)
        {
            if (m_args[i] == name)
                values.Add(m_args[i + 1]);
        }
        return values;
    }

    public string Required(string name)
    {
        return All(name).FirstOrDefault() ?? throw new ArgumentException($"{name} is required");
    }

    public string? Optional(string name)
    {
        return All(name).FirstOrDefault();
    }

    public int Number(string name, int fallback)
    {
        var value = Optional(name);
        return value == null ? fallback : int.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
    }

    #endregion
}
