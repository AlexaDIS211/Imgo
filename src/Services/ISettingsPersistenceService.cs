using Imgo.Models;

namespace Imgo.Services;

public interface ISettingsPersistenceService
{
    PersistedSettings Load();
    void Save(PersistedSettings settings);
}
