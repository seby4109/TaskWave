namespace TaskWave.Application.Common;

public class AppException(string message) : Exception(message);

public sealed class NotFoundException(string message) : AppException(message);

public sealed class ConflictException(string message) : AppException(message);

public sealed class ForbiddenException(string message) : AppException(message);

public sealed class UnauthorizedAppException(string message) : AppException(message);

public sealed class DomainValidationException(string message) : AppException(message);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);

public static class Paging
{
    public static (int Page, int PageSize) Normalize(int page, int pageSize)
    {
        if (page < 1)
        {
            page = 1;
        }

        if (pageSize < 1)
        {
            pageSize = 25;
        }

        if (pageSize > 200)
        {
            pageSize = 200;
        }

        return (page, pageSize);
    }
}
