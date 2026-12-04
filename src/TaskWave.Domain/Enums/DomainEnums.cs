namespace TaskWave.Domain.Enums;

public enum WorkItemKind
{
    Bug = 1,
    Task = 2,
    Story = 3,
    Epic = 4,
    Incident = 5,
    Problem = 6,
    ChangeRequest = 7,
    Feature = 8
}

public enum WorkItemPriority
{
    Low = 1,
    Medium = 2,
    High = 3,
    Critical = 4,
    Blocker = 5
}

public enum WorkflowCategory
{
    Todo = 1,
    InProgress = 2,
    Done = 3
}

public enum WorkItemLinkType
{
    Relates = 1,
    Blocks = 2,
    Duplicates = 3,
    Clones = 4
}

public enum DependencyKind
{
    FinishToStart = 1,
    StartToStart = 2,
    FinishToFinish = 3
}

public enum NotificationChannel
{
    InApp = 1,
    Email = 2
}

public enum DeliveryStatus
{
    Pending = 1,
    Sent = 2,
    Failed = 3,
    Skipped = 4
}

public enum SecurityEventType
{
    LoginSucceeded = 1,
    LoginFailed = 2,
    RefreshSucceeded = 3,
    RefreshFailed = 4,
    Logout = 5,
    RegisterSucceeded = 6,
    LockedOut = 7
}
