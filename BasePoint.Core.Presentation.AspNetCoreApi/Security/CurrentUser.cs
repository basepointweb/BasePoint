using BasePoint.Core.Application.Services.Interfaces;
using System.Security.Claims;

namespace BasePoint.Core.Presentation.AspNetCoreApi.Security
{
    public class CurrentUser : ICurrentUser
    {
        private const string SubjectClaim = "sub";

        private readonly IHttpContextAccessor _httpContextAccessor;

        public CurrentUser(IHttpContextAccessor httpContextAccessor)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        protected ClaimsPrincipal Principal => _httpContextAccessor.HttpContext?.User;

        // The token handler may or may not rename "sub" to NameIdentifier.
        public virtual Guid Id =>
            Guid.TryParse(FindClaim(SubjectClaim) ?? FindClaim(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;

        public virtual bool IsAuthenticated => Principal?.Identity?.IsAuthenticated ?? false;

        public virtual IEnumerable<Claim> Claims => Principal?.Claims ?? [];

        public virtual string FindClaim(string type) => Principal?.FindFirst(type)?.Value;

        public virtual bool IsInRole(string role) => Principal?.IsInRole(role) ?? false;
    }
}
