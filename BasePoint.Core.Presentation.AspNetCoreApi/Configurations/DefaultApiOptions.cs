namespace BasePoint.Core.Presentation.AspNetCoreApi.Configurations
{
    public class DefaultApiOptions
    {
        internal bool AuthenticationIsRequired { get; private set; }

        internal string[] RequiredRoles { get; private set; } = [];

        /// <summary>Adds the field of the bearer token to Swagger.</summary>
        public bool SwaggerBearerAuthentication { get; set; }

        /// <summary>Middlewares added after the authorization and before the controllers, such as UseRateLimiter.</summary>
        public Action<WebApplication> UseMiddlewares { get; set; }

        /// <summary>
        /// An endpoint without an attribute asks for an authenticated user, with one of the roles when given.
        /// </summary>
        public void RequireAuthentication(params string[] roles)
        {
            AuthenticationIsRequired = true;
            RequiredRoles = roles;
        }
    }
}
