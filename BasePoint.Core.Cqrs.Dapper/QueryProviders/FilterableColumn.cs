using System.Globalization;

namespace BasePoint.Core.Cqrs.Dapper.QueryProviders
{
    /// <summary>
    /// A column that the client is allowed to filter by: its name in the SQL and how to convert the received text to its type.
    /// </summary>
    public record FilterableColumn(string SqlName, Func<string, object> Convert)
    {
        public static FilterableColumn Text(string sqlName) => new(sqlName, value => value);

        /// <summary>
        /// One text filter over several columns, joined by a space. A null column is skipped. The names are written
        /// into the SQL: never pass received text.
        /// </summary>
        public static FilterableColumn Search(params string[] sqlNames) =>
            Text($"CONCAT_WS(' ', {string.Join(", ", sqlNames)})");

        public static FilterableColumn Integer(string sqlName) =>
            new(sqlName, value => int.Parse(value, CultureInfo.InvariantCulture));

        public static FilterableColumn Decimal(string sqlName) =>
            new(sqlName, value => decimal.Parse(value, CultureInfo.InvariantCulture));

        public static FilterableColumn Boolean(string sqlName) => new(sqlName, value => bool.Parse(value));

        public static FilterableColumn DateTime(string sqlName) =>
            new(sqlName, value => System.DateTime.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind));

        /// <summary>For ids stored as text.</summary>
        public static FilterableColumn Guid(string sqlName) => new(sqlName, value => System.Guid.Parse(value).ToString());

        /// <summary>For enums stored as numbers. Accepts the name or the number of a defined value.</summary>
        public static FilterableColumn Enum<TEnum>(string sqlName) where TEnum : struct, System.Enum =>
            new(sqlName, value =>
            {
                if (!System.Enum.TryParse<TEnum>(value, true, out var parsed) || !System.Enum.IsDefined(parsed))
                    throw new FormatException();

                return System.Convert.ToInt32(parsed);
            });
    }
}
