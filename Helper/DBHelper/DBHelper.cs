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


        // QueryAsync<T>
        public async static Task<IEnumerable<T>> RunProc<T>(string sql, object param = null)
        {
            using (var conn = GetConnection())
            {
                var data = await conn.QueryAsync<T>(sql, param, commandType: CommandType.StoredProcedure);
                return data;

            }
        }

        // ExecuteAsync
        public static async Task<int> RunProcExecuteAsync(string sql, object param = null)
        {
            using (var conn = GetConnection())
            {
                var data = await conn.ExecuteAsync(sql, param, commandType: CommandType.StoredProcedure);
                return data;
            }
        }

        // ExecuteScalarAsync<T>
        public static async Task<T> RunProcExecuteScalarAsync<T>(string sql, object param = null)
        {
            using (var conn = GetConnection())
            {
                var data = await conn.ExecuteScalarAsync<T>(sql, param, commandType: CommandType.StoredProcedure);
                return data;
            }
        }

        // QueryFirstOrDefaultAsync<T>
        public static async Task<T> RunProcQueryFirstOrDefaultAsync<T>(string sql, object param = null)
        {
            using (var conn = GetConnection())
            {
                var data = await conn.QueryFirstOrDefaultAsync<T>(sql, param, commandType: CommandType.StoredProcedure);
                return data;
            }
        }

        // QuerySingleOrDefaultAsync<T>
        public static async Task<T> RunProcQuerySingleOrDefaultAsync<T>(string sql, object param = null)
        {
            using (var conn = GetConnection())
            {
                var data = await conn.QuerySingleOrDefaultAsync<T>(sql, param, commandType: CommandType.StoredProcedure);
                return data;
            }
        }

        // QuerySingleAsync<T>
        public static async Task<T> RunProcQuerySingleAsync<T>(string sql, object param = null)
        {
            using (var conn = GetConnection())
            {
                var data = await conn.QuerySingleAsync<T>(sql, param, commandType: CommandType.StoredProcedure);
                return data;
            }
        }

        // QueryFirstAsync<T>
        public static async Task<T> RunProcQueryFirstAsync<T>(string sql, object param = null)
        {
            using (var conn = GetConnection())
            {
                var data = await conn.QueryFirstAsync<T>(sql, param, commandType: CommandType.StoredProcedure);
                return data;
            }
        }
    }
}
