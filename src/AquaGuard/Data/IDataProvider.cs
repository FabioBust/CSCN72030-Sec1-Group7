namespace AquaGuard.Data;

public interface IDataProvider
{
    string? ReadNextRecord();
}
