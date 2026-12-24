namespace Domain.Chat;

public interface IMessageStore
{
    Task AddAsync(Message message, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Message>> ListByRoomAsync(
        Guid roomId,
        CancellationToken cancellationToken = default
    );

    Task RemoveAsync(IReadOnlyList<Message> messages, CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
