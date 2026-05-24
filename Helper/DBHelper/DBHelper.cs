using Dapper;
using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Helper.DBHelper
{
    public static class DBHelper
    {
        public static SqlConnection GetConnection()
        {
            var sqlconnection = new SqlConnection(DBCon.ConnectionString);
            sqlconnection.Open();
            return sqlconnection;
        }

        public static async Task<T?> QueryFirstOrDefaultAsync<T>(
            string sql,
            object? param = null)
        {
            using var conn = GetConnection();

            return await conn.QueryFirstOrDefaultAsync<T>(
                sql,
                param,
                commandType: CommandType.Text);
        }

        public static async Task<int> ExecuteAsync(
            string sql,
            object? param = null)
        {
            using var conn = GetConnection();

            return await conn.ExecuteAsync(
                sql,
                param,
                commandType: CommandType.Text);
        }

        public static async Task<IEnumerable<T>> QueryAsync<T>(
            string sql,
            object? param = null)
        {
            using var conn = GetConnection();

            return await conn.QueryAsync<T>(
                sql,
                param,
                commandType: CommandType.Text);
        }
    }
}
