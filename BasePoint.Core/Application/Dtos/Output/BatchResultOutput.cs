namespace BasePoint.Core.Application.Dtos.Output
{
    public class BatchFailureOutput
    {
        public Guid Id { get; set; }
        public string Label { get; set; }
        public string Message { get; set; }
    }

    public class BatchResultOutput
    {
        public int Succeeded { get; set; }
        public IList<BatchFailureOutput> Failures { get; set; } = [];
    }
}
