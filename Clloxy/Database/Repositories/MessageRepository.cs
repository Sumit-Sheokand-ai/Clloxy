using SQLite;
using Clloxy.Database.Models;

namespace Clloxy.Database.Repositories
{
    public class MessageRepository
    {
        private readonly LocalDatabase _db;

        public MessageRepository(LocalDatabase db)
        {
            _db = db;
        }

        public async Task InsertAsync(LocalMessage message)
        {
            var conn = await _db.GetConnectionAsync();
            await conn.InsertAsync(message);
        }

        public async Task<List<LocalMessage>> GetByConversationAsync(
            string conversationId, int limit = 50, int offset = 0)
        {
            var conn = await _db.GetConnectionAsync();
            return await conn.Table<LocalMessage>()
                .Where(m => m.ConversationId == conversationId)
                .OrderByDescending(m => m.Timestamp)
                .Skip(offset)
                .Take(limit)
                .ToListAsync();
        }

        public async Task UpdateStatusAsync(string messageId, string status)
        {
            var conn = await _db.GetConnectionAsync();
            await conn.ExecuteAsync(
                "UPDATE messages SET Status = ? WHERE Id = ?",
                status, messageId);
        }

        public async Task DeleteAsync(string messageId)
        {
            var conn = await _db.GetConnectionAsync();
            await conn.DeleteAsync<LocalMessage>(messageId);
        }

        public async Task DeleteAllForConversationAsync(string conversationId)
        {
            var conn = await _db.GetConnectionAsync();
            await conn.ExecuteAsync(
                "DELETE FROM messages WHERE ConversationId = ?",
                conversationId);
        }
    }
}
