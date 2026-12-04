using Microsoft.EntityFrameworkCore;
using TaskWave.Application.Abstractions;
using TaskWave.Application.Common;
using TaskWave.Application.Contracts;
using TaskWave.Application.Security;
using TaskWave.Domain.Enums;
using TaskWave.Domain.Notifications;
using TaskWave.Domain.WorkItems;

namespace TaskWave.Application.Services;

public sealed class WorkItemService(
    ITaskWaveData data,
    OrganizationGuard guard,
    IWorkItemNumberAllocator numbers,
    IMetricsProvider metrics,
    IBackgroundJobScheduler jobs)
{
    public async Task<PagedResult<WorkItemResponse>> ListAsync(Guid? projectId, int page, int pageSize, CancellationToken cancellationToken)
    {
        await guard.EnsureMemberAsync(cancellationToken);
        (page, pageSize) = Paging.Normalize(page, pageSize);
        var query = ScopedItems();
        if (projectId is Guid requested)
        {
            query = query.Where(item => item.ProjectId == requested);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(item => item.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new PagedResult<WorkItemResponse>(await MapManyAsync(items, cancellationToken), page, pageSize, total);
    }

    public async Task<WorkItemResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var item = await LoadAsync(id, cancellationToken);
        return (await MapManyAsync([item], cancellationToken)).Single();
    }

    public async Task<WorkItemResponse> CreateAsync(WorkItemWriteRequest request, CancellationToken cancellationToken)
    {
        await guard.EnsureMemberAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(request.Title))
        {
            throw new DomainValidationException("Title is required.");
        }

        var project = await data.Projects.Query.FirstOrDefaultAsync(item => item.Id == request.ProjectId && item.OrganizationId == guard.OrganizationId, cancellationToken)
            ?? throw new NotFoundException("Project was not found.");
        await OrganizationService.EnsureWorkItemTypesAsync(data, guard.OrganizationId, cancellationToken);
        var type = await data.WorkItemTypes.Query.FirstOrDefaultAsync(item => item.OrganizationId == guard.OrganizationId && item.Kind == request.Kind, cancellationToken)
            ?? throw new NotFoundException("Work item type was not found.");
        var workflowId = await DefaultWorkflowIdAsync(project.Id, cancellationToken);
        var statuses = await data.WorkflowStatuses.Query.Where(status => status.WorkflowId == workflowId).ToListAsync(cancellationToken);
        var status = request.StatusId is Guid requestedStatus
            ? statuses.FirstOrDefault(item => item.Id == requestedStatus) ?? throw new DomainValidationException("Status does not belong to the project workflow.")
            : statuses.FirstOrDefault(item => item.IsInitial) ?? throw new AppException("Workflow has no initial status.");
        if (request.AssigneeId is Guid assignee && !await IsMemberAsync(assignee, cancellationToken))
        {
            throw new DomainValidationException("Assignee is not a member of the organization.");
        }

        WorkItem? created = null;
        await data.ExecuteInTransactionAsync(async transactionToken =>
        {
            var number = await numbers.AllocateAsync(project.Id, transactionToken);
            created = new WorkItem
            {
                ProjectId = project.Id,
                TypeId = type.Id,
                StatusId = status.Id,
                Number = number,
                Title = request.Title.Trim(),
                Description = request.Description?.Trim(),
                Priority = request.Priority,
                AssigneeId = request.AssigneeId,
                ReporterId = guard.UserId,
                ParentId = request.ParentId,
                StoryPoints = request.StoryPoints
            };
            await data.WorkItems.AddAsync(created, transactionToken);
            await data.Watchers.AddAsync(new Watcher { WorkItemId = created.Id, UserId = guard.UserId }, transactionToken);
            if (request.AssigneeId is Guid assigned && assigned != guard.UserId)
            {
                await data.Watchers.AddAsync(new Watcher { WorkItemId = created.Id, UserId = assigned }, transactionToken);
                await AddNotificationAsync(assigned, created, "You were assigned a work item.", transactionToken);
            }

            await data.SaveChangesAsync(transactionToken);
        }, cancellationToken);

        metrics.RecordWorkItemCreated();
        jobs.EnqueueNotificationDispatch();
        return (await MapManyAsync([created!], cancellationToken)).Single();
    }

    public async Task<WorkItemResponse> UpdateAsync(Guid id, WorkItemUpdateRequest request, CancellationToken cancellationToken)
    {
        var item = await LoadAsync(id, cancellationToken);
        if (string.IsNullOrWhiteSpace(request.Title))
        {
            throw new DomainValidationException("Title is required.");
        }

        if (request.StatusId is Guid statusId && statusId != item.StatusId)
        {
            var allowed = await data.WorkflowTransitions.Query.AnyAsync(
                transition => transition.FromStatusId == item.StatusId && transition.ToStatusId == statusId,
                cancellationToken);
            if (!allowed)
            {
                throw new ConflictException("That status transition is not allowed by the project workflow.");
            }

            item.StatusId = statusId;
        }

        if (request.AssigneeId is Guid assignee && !await IsMemberAsync(assignee, cancellationToken))
        {
            throw new DomainValidationException("Assignee is not a member of the organization.");
        }

        var previousAssignee = item.AssigneeId;
        item.Title = request.Title.Trim();
        item.Description = request.Description?.Trim();
        item.Priority = request.Priority;
        item.AssigneeId = request.AssigneeId;
        item.ParentId = request.ParentId;
        item.StoryPoints = request.StoryPoints;
        if (request.AssigneeId is Guid newAssignee && newAssignee != previousAssignee)
        {
            if (!await data.Watchers.Query.AnyAsync(watcher => watcher.WorkItemId == item.Id && watcher.UserId == newAssignee, cancellationToken))
            {
                await data.Watchers.AddAsync(new Watcher { WorkItemId = item.Id, UserId = newAssignee }, cancellationToken);
            }

            await AddNotificationAsync(newAssignee, item, "A work item was assigned to you.", cancellationToken);
            jobs.EnqueueNotificationDispatch();
        }

        await data.SaveChangesAsync(cancellationToken);
        return (await MapManyAsync([item], cancellationToken)).Single();
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var item = await LoadAsync(id, cancellationToken);
        data.WorkItems.Remove(item);
        await data.SaveChangesAsync(cancellationToken);
    }

    private IQueryable<WorkItem> ScopedItems() =>
        from item in data.WorkItems.Query
        join project in data.Projects.Query on item.ProjectId equals project.Id
        where project.OrganizationId == guard.OrganizationId
        select item;

    private async Task<WorkItem> LoadAsync(Guid id, CancellationToken cancellationToken)
    {
        await guard.EnsureMemberAsync(cancellationToken);
        return await ScopedItems().FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new NotFoundException("Work item was not found.");
    }

    private async Task<Guid> DefaultWorkflowIdAsync(Guid projectId, CancellationToken cancellationToken) =>
        await data.ProjectWorkflows.Query
            .Where(link => link.ProjectId == projectId && link.IsDefault)
            .Select(link => link.WorkflowId)
            .FirstOrDefaultAsync(cancellationToken) is var workflowId && workflowId != Guid.Empty
            ? workflowId
            : throw new AppException("Project has no default workflow.");

    private async Task<bool> IsMemberAsync(Guid userId, CancellationToken cancellationToken) =>
        await data.OrganizationUsers.Query.AnyAsync(membership => membership.OrganizationId == guard.OrganizationId && membership.UserId == userId, cancellationToken);

    private async Task AddNotificationAsync(Guid userId, WorkItem item, string title, CancellationToken cancellationToken)
    {
        var user = await data.Users.Query.FirstAsync(candidate => candidate.Id == userId, cancellationToken);
        await data.Notifications.AddAsync(new Notification
        {
            UserId = userId,
            Title = title,
            Body = item.Title,
            Channel = NotificationChannel.InApp,
            IsDelivered = true,
            TemplateKey = "workitem.assigned",
            RelatedEntityId = item.Id
        }, cancellationToken);
        await data.Notifications.AddAsync(new Notification
        {
            UserId = userId,
            Title = title,
            Body = $"{item.Title} ({user.Email})",
            Channel = NotificationChannel.Email,
            IsDelivered = false,
            TemplateKey = "workitem.assigned",
            RelatedEntityId = item.Id
        }, cancellationToken);
    }

    private async Task<IReadOnlyList<WorkItemResponse>> MapManyAsync(IReadOnlyList<WorkItem> items, CancellationToken cancellationToken)
    {
        if (items.Count == 0)
        {
            return [];
        }

        var projectIds = items.Select(item => item.ProjectId).Distinct().ToArray();
        var typeIds = items.Select(item => item.TypeId).Distinct().ToArray();
        var statusIds = items.Select(item => item.StatusId).Distinct().ToArray();
        var projects = await data.Projects.Query.Where(project => projectIds.Contains(project.Id)).ToDictionaryAsync(project => project.Id, cancellationToken);
        var types = await data.WorkItemTypes.Query.Where(type => typeIds.Contains(type.Id)).ToDictionaryAsync(type => type.Id, cancellationToken);
        var statuses = await data.WorkflowStatuses.Query.Where(status => statusIds.Contains(status.Id)).ToDictionaryAsync(status => status.Id, cancellationToken);
        return items.Select(item =>
        {
            var key = projects[item.ProjectId].Key;
            var type = types[item.TypeId];
            var status = statuses[item.StatusId];
            return new WorkItemResponse(
                item.Id,
                item.ProjectId,
                $"{key}-{item.Number}",
                item.Number,
                item.Title,
                item.Description,
                type.Kind,
                type.Name,
                item.Priority,
                item.StatusId,
                status.Name,
                item.AssigneeId,
                item.ReporterId,
                item.ParentId,
                item.StoryPoints,
                item.CreatedAt,
                item.UpdatedAt);
        }).ToList();
    }
}

public sealed class CommentService(ITaskWaveData data, OrganizationGuard guard, IBackgroundJobScheduler jobs)
{
    public async Task<PagedResult<CommentResponse>> ListAsync(Guid? workItemId, int page, int pageSize, CancellationToken cancellationToken)
    {
        await guard.EnsureMemberAsync(cancellationToken);
        (page, pageSize) = Paging.Normalize(page, pageSize);
        var query = Scoped();
        if (workItemId is Guid requested)
        {
            query = query.Where(comment => comment.WorkItemId == requested);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(comment => comment.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(comment => new CommentResponse(comment.Id, comment.WorkItemId, comment.AuthorId, comment.Body, comment.CreatedAt, comment.UpdatedAt))
            .ToListAsync(cancellationToken);
        return new PagedResult<CommentResponse>(items, page, pageSize, total);
    }

    public async Task<CommentResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var comment = await LoadAsync(id, cancellationToken);
        return Map(comment);
    }

    public async Task<CommentResponse> CreateAsync(CommentWriteRequest request, CancellationToken cancellationToken)
    {
        await guard.EnsureMemberAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(request.Body))
        {
            throw new DomainValidationException("Comment body is required.");
        }

        var workItem = await (
            from item in data.WorkItems.Query
            join project in data.Projects.Query on item.ProjectId equals project.Id
            where item.Id == request.WorkItemId && project.OrganizationId == guard.OrganizationId
            select item).FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException("Work item was not found.");
        var comment = new Comment
        {
            WorkItemId = workItem.Id,
            AuthorId = guard.UserId,
            Body = request.Body.Trim()
        };
        await data.Comments.AddAsync(comment, cancellationToken);
        var watcherIds = await data.Watchers.Query.Where(watcher => watcher.WorkItemId == workItem.Id && watcher.UserId != guard.UserId).Select(watcher => watcher.UserId).ToListAsync(cancellationToken);
        foreach (var watcherId in watcherIds)
        {
            await data.Notifications.AddAsync(new Notification
            {
                UserId = watcherId,
                Title = "New comment",
                Body = comment.Body,
                Channel = NotificationChannel.InApp,
                IsDelivered = true,
                TemplateKey = "workitem.comment",
                RelatedEntityId = workItem.Id
            }, cancellationToken);
        }

        await data.SaveChangesAsync(cancellationToken);
        if (watcherIds.Count > 0)
        {
            jobs.EnqueueNotificationDispatch();
        }

        return Map(comment);
    }

    public async Task<CommentResponse> UpdateAsync(Guid id, CommentUpdateRequest request, CancellationToken cancellationToken)
    {
        var comment = await LoadAsync(id, cancellationToken);
        if (comment.AuthorId != guard.UserId)
        {
            throw new ForbiddenException("Only the author can edit this comment.");
        }

        if (string.IsNullOrWhiteSpace(request.Body))
        {
            throw new DomainValidationException("Comment body is required.");
        }

        comment.Body = request.Body.Trim();
        await data.SaveChangesAsync(cancellationToken);
        return Map(comment);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var comment = await LoadAsync(id, cancellationToken);
        if (comment.AuthorId != guard.UserId)
        {
            throw new ForbiddenException("Only the author can delete this comment.");
        }

        data.Comments.Remove(comment);
        await data.SaveChangesAsync(cancellationToken);
    }

    private IQueryable<Comment> Scoped() =>
        from comment in data.Comments.Query
        join item in data.WorkItems.Query on comment.WorkItemId equals item.Id
        join project in data.Projects.Query on item.ProjectId equals project.Id
        where project.OrganizationId == guard.OrganizationId
        select comment;

    private async Task<Comment> LoadAsync(Guid id, CancellationToken cancellationToken)
    {
        await guard.EnsureMemberAsync(cancellationToken);
        return await Scoped().FirstOrDefaultAsync(comment => comment.Id == id, cancellationToken)
            ?? throw new NotFoundException("Comment was not found.");
    }

    private static CommentResponse Map(Comment comment) =>
        new(comment.Id, comment.WorkItemId, comment.AuthorId, comment.Body, comment.CreatedAt, comment.UpdatedAt);
}

public sealed class AttachmentService(
    ITaskWaveData data,
    OrganizationGuard guard,
    IStorageProvider storage,
    Microsoft.Extensions.Options.IOptions<AttachmentOptions> options)
{
    public async Task<AttachmentResponse> UploadAsync(Guid workItemId, string fileName, string contentType, Stream content, long size, CancellationToken cancellationToken)
    {
        await guard.EnsureMemberAsync(cancellationToken);
        if (size <= 0)
        {
            throw new DomainValidationException("File is empty.");
        }

        if (size > options.Value.MaxBytes)
        {
            throw new DomainValidationException("File exceeds the configured size limit.");
        }

        var exists = await (
            from item in data.WorkItems.Query
            join project in data.Projects.Query on item.ProjectId equals project.Id
            where item.Id == workItemId && project.OrganizationId == guard.OrganizationId
            select item.Id).AnyAsync(cancellationToken);
        if (!exists)
        {
            throw new NotFoundException("Work item was not found.");
        }

        var safeName = Path.GetFileName(string.IsNullOrWhiteSpace(fileName) ? "file" : fileName);
        var objectKey = $"{guard.OrganizationId}/{workItemId}/{Guid.CreateVersion7():N}-{safeName}";
        var bucket = options.Value.Bucket;
        await storage.EnsureBucketAsync(bucket, cancellationToken);
        await storage.UploadAsync(bucket, objectKey, content, size, string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType, cancellationToken);
        var attachment = new Attachment
        {
            WorkItemId = workItemId,
            FileName = safeName,
            ContentType = string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType,
            SizeBytes = size,
            Bucket = bucket,
            ObjectKey = objectKey,
            UploadedBy = guard.UserId
        };
        await data.Attachments.AddAsync(attachment, cancellationToken);
        await data.SaveChangesAsync(cancellationToken);
        return Map(attachment);
    }

    public async Task<(AttachmentResponse Metadata, Stream Content)> DownloadAsync(Guid id, CancellationToken cancellationToken)
    {
        var attachment = await LoadAsync(id, cancellationToken);
        var stream = await storage.DownloadAsync(attachment.Bucket, attachment.ObjectKey, cancellationToken);
        return (Map(attachment), stream);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var attachment = await LoadAsync(id, cancellationToken);
        await storage.DeleteAsync(attachment.Bucket, attachment.ObjectKey, cancellationToken);
        data.Attachments.Remove(attachment);
        await data.SaveChangesAsync(cancellationToken);
    }

    private async Task<Attachment> LoadAsync(Guid id, CancellationToken cancellationToken)
    {
        await guard.EnsureMemberAsync(cancellationToken);
        return await (
            from attachment in data.Attachments.Query
            join item in data.WorkItems.Query on attachment.WorkItemId equals item.Id
            join project in data.Projects.Query on item.ProjectId equals project.Id
            where attachment.Id == id && project.OrganizationId == guard.OrganizationId
            select attachment).FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException("Attachment was not found.");
    }

    private static AttachmentResponse Map(Attachment attachment) =>
        new(attachment.Id, attachment.WorkItemId, attachment.FileName, attachment.ContentType, attachment.SizeBytes, attachment.CreatedAt);
}

public sealed class AttachmentOptions
{
    public const string SectionName = "Minio";

    public string Bucket { get; set; } = "taskwave";

    public long MaxBytes { get; set; } = 20 * 1024 * 1024;
}
