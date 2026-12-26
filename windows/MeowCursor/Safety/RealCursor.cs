using MeowCursor.Guard;

namespace MeowCursor.Safety;

internal sealed class RealCursor : ICursor
{
    public bool Hide() => SystemCursor.Hide();
    public bool Show() => SystemCursor.Show();
    public bool Restore() => SystemCursor.Restore();
}
