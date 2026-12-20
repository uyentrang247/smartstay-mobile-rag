using Microsoft.EntityFrameworkCore;
using RentalManagement.MobileApi.Data;
using RentalManagement.MobileApi.Models.Entities;

namespace RentalManagement.MobileApi.Services;

public class NotificationService(AppDbContext db)
{
    public async Task<Notification> CreateAsync(long userId, string title, string message, string targetType, long targetId, CancellationToken cancellationToken = default)
    {
        if (userId <= 0 || !await db.Users.AnyAsync(x => x.Id == userId && !x.IsDeleted, cancellationToken))
            throw new ArgumentException("Người nhận không tồn tại.", nameof(userId));
        if (targetType is not ("INVOICE" or "MAINTENANCE"))
            throw new ArgumentException("Loại thông báo không hợp lệ.", nameof(targetType));
        var notification = new Notification { UserId = userId, Title = title, Message = message, TargetType = targetType, TargetId = targetId };
        db.Notifications.Add(notification);
        await db.SaveChangesAsync(cancellationToken);
        return notification;
    }

    public Task<List<Notification>> ListAsync(long userId, CancellationToken cancellationToken = default) =>
        db.Notifications.AsNoTracking().Where(x => x.UserId == userId && !x.IsDeleted)
            .OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).Take(100).ToListAsync(cancellationToken);

    public Task<int> UnreadCountAsync(long userId, CancellationToken cancellationToken = default) =>
        db.Notifications.CountAsync(x => x.UserId == userId && !x.IsDeleted && !x.IsRead, cancellationToken);

    public async Task<bool> MarkReadAsync(long userId, long notificationId, CancellationToken cancellationToken = default)
    {
        var notification = await db.Notifications.FirstOrDefaultAsync(x => x.Id == notificationId && x.UserId == userId && !x.IsDeleted, cancellationToken);
        if (notification is null) return false;
        if (!notification.IsRead)
        {
            notification.IsRead = true;
            notification.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
        }
        return true;
    }
}
