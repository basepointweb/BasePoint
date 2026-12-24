using System.Security.Claims;

namespace BasePoint.Core.Application.Services.Interfaces
{
    /// <summary>User authenticated in the current request.</summary>
    public interface ICurrentUser
    {
        /// <summary>Id of the token, or <see cref="Guid.Empty"/> when there is none.</summary>
        Guid Id { get; }

        bool IsAuthenticated { get; }

        IEnumerable<Claim> Claims { get; }

        /// <summary>Value of the first claim of the type, or null.</summary>
        string FindClaim(string type);

        bool IsInRole(string role);
    }
}
