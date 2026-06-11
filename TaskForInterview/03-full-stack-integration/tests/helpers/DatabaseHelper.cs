using Npgsql;
using System.Data;

namespace EcommerceTests.Helpers
{
    public class DatabaseHelper
    {
        private readonly string _connectionString;
        private NpgsqlConnection _connection;

        public DatabaseHelper(string host, int port, string database, string username, string password)
        {
            _connectionString = new NpgsqlConnectionStringBuilder
            {
                Host = host,
                Port = port,
                Database = database,
                Username = username,
                Password = password,
                Timeout = 10,
                CommandTimeout = 30
            }.ConnectionString;

            _connection = new NpgsqlConnection(_connectionString);
        }

        public void Connect()
        {
            if (_connection.State != ConnectionState.Open)
            {
                _connection.Open();
            }
        }

        public void Disconnect()
        {
            if (_connection != null && _connection.State == ConnectionState.Open)
            {
                _connection.Close();
            }
        }

        public Order GetOrderById(string orderId)
        {
            using var command = new NpgsqlCommand("SELECT * FROM orders WHERE order_id = @orderId", _connection);
            command.Parameters.AddWithValue("orderId", orderId);

            using var reader = command.ExecuteReader();
            if (!reader.Read())
            {
                throw new InvalidOperationException($"Order with ID '{orderId}' not found.");
            }

            return new Order
            {
                OrderId = reader.GetString(reader.GetOrdinal("order_id")),
                CustomerEmail = reader.GetString(reader.GetOrdinal("customer_email")),
                OriginalAmount = reader.GetDecimal(reader.GetOrdinal("original_amount")),
                DiscountAmount = reader.GetDecimal(reader.GetOrdinal("discount_amount")),
                FinalAmount = reader.GetDecimal(reader.GetOrdinal("final_amount")),
                PromotionCode = reader.IsDBNull(reader.GetOrdinal("promotion_code")) ? string.Empty : reader.GetString(reader.GetOrdinal("promotion_code")),
                Status = reader.GetString(reader.GetOrdinal("status")),
                CreatedAt = reader.GetDateTime(reader.GetOrdinal("created_at"))
            };
        }

        public AuditLog GetAuditLogByOrderId(string orderId)
        {
            using var command = new NpgsqlCommand("SELECT * FROM promotion_audit_log WHERE order_id = @orderId ORDER BY audit_id DESC LIMIT 1", _connection);
            command.Parameters.AddWithValue("orderId", orderId);

            using var reader = command.ExecuteReader();
            if (!reader.Read())
            {
                throw new InvalidOperationException($"Audit log for order '{orderId}' not found.");
            }

            return new AuditLog
            {
                AuditId = reader.GetInt32(reader.GetOrdinal("audit_id")),
                PromotionId = reader.GetString(reader.GetOrdinal("promotion_id")),
                OrderId = reader.GetString(reader.GetOrdinal("order_id")),
                DiscountApplied = reader.GetDecimal(reader.GetOrdinal("discount_applied")),
                UsedAt = reader.GetDateTime(reader.GetOrdinal("used_at"))
            };
        }

        public void DeleteOrder(string orderId)
        {
            using var command = new NpgsqlCommand("DELETE FROM orders WHERE order_id = @orderId", _connection);
            command.Parameters.AddWithValue("orderId", orderId);
            command.ExecuteNonQuery();
        }

        public bool VerifyOrderTotals(string orderId, decimal expectedOriginal,
            decimal expectedDiscount, decimal expectedFinal)
        {
            var order = GetOrderById(orderId);

            return order.OriginalAmount == expectedOriginal
                   && order.DiscountAmount == expectedDiscount
                   && order.FinalAmount == expectedFinal;
        }
    }

    public class Order
    {
        public string OrderId { get; set; }
        public string CustomerEmail { get; set; }
        public decimal OriginalAmount { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal FinalAmount { get; set; }
        public string PromotionCode { get; set; }
        public string Status { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class AuditLog
    {
        public int AuditId { get; set; }
        public string PromotionId { get; set; }
        public string OrderId { get; set; }
        public decimal DiscountApplied { get; set; }
        public DateTime UsedAt { get; set; }
    }
}
