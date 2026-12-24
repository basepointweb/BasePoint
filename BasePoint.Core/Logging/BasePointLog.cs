using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace BasePoint.Core.Logging
{
    /// <summary>
    /// Where the framework writes the detail of the errors it hides from the caller.
    /// DefaultApiConfiguration sets the factory; other hosts have to set it, or nothing is written.
    /// </summary>
    public static class BasePointLog
    {
        public static ILoggerFactory LoggerFactory { get; set; } = NullLoggerFactory.Instance;

        public static ILogger CreateLogger(Type type) => LoggerFactory.CreateLogger(type.FullName);
    }
}
