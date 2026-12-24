using Dapper;
using System.Data;
using System.Globalization;

namespace BasePoint.Core.Cqrs.Dapper.Handlers
{
    /// <summary>
    /// Lets Dapper read and write <see cref="DateOnly"/> and its nullable. Register it once, with
    /// SqlMapper.AddTypeHandler(new DateOnlyTypeHandler()).
    /// </summary>
    public class DateOnlyTypeHandler : SqlMapper.TypeHandler<DateOnly>
    {
        public override void SetValue(IDbDataParameter parameter, DateOnly value)
        {
            parameter.DbType = DbType.Date;
            parameter.Value = value.ToDateTime(TimeOnly.MinValue);
        }

        /// <summary>The time of a date with time is discarded.</summary>
        public override DateOnly Parse(object value) => value switch
        {
            DateOnly date => date,
            DateTime dateTime => DateOnly.FromDateTime(dateTime),
            _ => DateOnly.FromDateTime(DateTime.Parse((string)value, CultureInfo.InvariantCulture))
        };
    }
}
