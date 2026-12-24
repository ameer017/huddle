using Domain.Chat;
using Microsoft.EntityFrameworkCore;

namespace Persistence.Chat;

public class MessageStore : IMessageStore
{
    private readonly HuddleDbContext _context;

    public MessageStore(HuddleDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(Message message, CancellationToken cancellationToken = default)
    {
        await _context.Messages.AddAsync(message, cancellationToken);
    }

    public async Task<IReadOnlyList<Message>> ListByRoomAsync(
        Guid roomId,
        CancellationToken cancellationToken = default
    ) =>
        await _context
            .Messages.Where(message => message.RoomId == roomId)
            .ToListAsync(cancellationToken);

    public Task RemoveAsync(
        IReadOnlyList<Message> messages,
        CancellationToken cancellationToken = default
    )
    {
        _context.Messages.RemoveRange(messages);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        _context.SaveChangesAsync(cancellationToken);
}
