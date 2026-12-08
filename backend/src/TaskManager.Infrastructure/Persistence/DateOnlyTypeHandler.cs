using System.Data;
using Dapper;

namespace TaskManager.Infrastructure.Persistence;

/// <summary>Maps SQL Server <c>date</c> to <see cref="DateOnly"/>, without depending on Dapper's own handling.</summary>
internal sealed class DateOnlyTypeHandler : SqlMapper.TypeHandler<DateOnly>
{
    public override DateOnly Parse(object value) =>
        value is DateOnly date ? date : DateOnly.FromDateTime((DateTime)value);

    public override void SetValue(IDbDataParameter parameter, DateOnly value)
    {
        parameter.DbType = DbType.Date;
        parameter.Value = value;
    }
}
