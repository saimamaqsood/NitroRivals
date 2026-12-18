using System.Data;
using Microsoft.Data.SqlClient;

namespace NitroRivals.Repositories;

public static class DbHelper
{
    private const string ConnectionString =
        "Server=localhost;Database=NitroRivalsDB;Trusted_Connection=True;TrustServerCertificate=True;";

    public static SqlConnection GetConnection()
    {
        return new SqlConnection(Environment.GetEnvironmentVariable("NITRO_RIVALS_SQL_CONNECTION")
            ?? ConnectionString);
    }

    private static void ConfigureCommand(SqlCommand cmd, string sqlOrProc, SqlParameter[] parameters)
    {
        string trimmed = sqlOrProc.Trim();
        bool looksLikeRawSql = trimmed.Contains(' ') ||
                              trimmed.StartsWith("SELECT ", StringComparison.OrdinalIgnoreCase) ||
                              trimmed.StartsWith("INSERT ", StringComparison.OrdinalIgnoreCase) ||
                              trimmed.StartsWith("UPDATE ", StringComparison.OrdinalIgnoreCase) ||
                              trimmed.StartsWith("DELETE ", StringComparison.OrdinalIgnoreCase) ||
                              trimmed.StartsWith("EXEC ", StringComparison.OrdinalIgnoreCase) ||
                              trimmed.StartsWith("EXECUTE ", StringComparison.OrdinalIgnoreCase);

        cmd.CommandType = looksLikeRawSql ? CommandType.Text : CommandType.StoredProcedure;

        if (parameters.Length > 0)
            cmd.Parameters.AddRange(parameters);
    }

    public static SqlParameter Param(string name, object? value)
    {
        return new SqlParameter(name, value ?? DBNull.Value);
    }

    public static SqlParameter Param(string name, SqlDbType dbType, object? value)
    {
        return new SqlParameter(name, dbType)
        {
            Value = value ?? DBNull.Value
        };
    }

    public static SqlParameter Param(string name, SqlDbType dbType, object? value, int size)
    {
        return new SqlParameter(name, dbType, size)
        {
            Value = value ?? DBNull.Value
        };
    }

    public static object? ExecuteScalar(string sql, params SqlParameter[] parameters)
    {
        using var conn = GetConnection();
        conn.Open();
        using var cmd = new SqlCommand(sql, conn);
        ConfigureCommand(cmd, sql, parameters);
        return cmd.ExecuteScalar();
    }

    public static int ExecuteNonQuery(string sql, params SqlParameter[] parameters)
    {
        using var conn = GetConnection();
        conn.Open();
        using var cmd = new SqlCommand(sql, conn);
        ConfigureCommand(cmd, sql, parameters);
        return cmd.ExecuteNonQuery();
    }

    public static DataTable ExecuteTable(string sql, params SqlParameter[] parameters)
    {
        using var conn = GetConnection();
        conn.Open();
        using var cmd = new SqlCommand(sql, conn);
        ConfigureCommand(cmd, sql, parameters);
        using var adapter = new SqlDataAdapter(cmd);
        var dt = new DataTable();
        adapter.Fill(dt);
        return dt;
    }
}
