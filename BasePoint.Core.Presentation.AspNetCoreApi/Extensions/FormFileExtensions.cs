namespace BasePoint.Core.Presentation.AspNetCoreApi.Extensions
{
    public static class FormFileExtensions
    {
        /// <summary>Content of the sent file, or null when none was sent.</summary>
        public static async Task<byte[]> ToByteArrayAsync(this IFormFile file, CancellationToken cancellationToken = default)
        {
            if (file is null)
                return null;

            using var content = new MemoryStream();

            await file.CopyToAsync(content, cancellationToken);

            return content.ToArray();
        }
    }
}
