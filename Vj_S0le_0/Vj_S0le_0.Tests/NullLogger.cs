using Vj_S0le_0.Core;

namespace Vj_S0le_0.Tests;

internal sealed class NullLogger : ILogger
{
    public void Info(string message) { }
    public void Warn(string message) { }
    public void Error(string message, Exception? ex = null) { }
    public void Debug(string message) { }
}
