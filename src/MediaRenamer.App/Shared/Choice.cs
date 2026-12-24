namespace MediaRenamer.App.Shared;

/// <summary>One option in a ComboBox: the value that is saved, and the text that is shown.</summary>
public sealed record Choice<T>(T Value, string Label)
{
    /// <summary>The label, so screen readers and UI Automation read the option's text.</summary>
    public override string ToString() => Label;
}
