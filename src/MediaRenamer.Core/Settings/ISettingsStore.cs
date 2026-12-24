namespace MediaRenamer.Core.Settings;

public interface ISettingsStore
{
    /// <summary>Loads the saved settings, or defaults when there is no usable file.</summary>
    AppSettings Load();

    void Save(AppSettings settings);
}
