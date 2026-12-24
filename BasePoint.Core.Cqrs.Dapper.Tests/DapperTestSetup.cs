using BasePoint.Core.Cqrs.Dapper.Handlers;
using Dapper;
using System.Runtime.CompilerServices;

namespace BasePoint.Core.Cqrs.Dapper.Tests
{
    internal static class DapperTestSetup
    {
        // The handlers of Dapper are global and registering them is not thread safe: the test classes run in
        // parallel, so they are registered once, before any test.
        [ModuleInitializer]
        internal static void RegisterTypeHandlers()
        {
            SqlMapper.AddTypeHandler(new MySqlGuidTypeHandler());
            SqlMapper.RemoveTypeMap(typeof(Guid));
            SqlMapper.AddTypeHandler(new DateOnlyTypeHandler());
        }
    }
}
