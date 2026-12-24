using BasePoint.Core.UnitOfWork;
using BasePoint.Core.UnitOfWork.Interfaces;
using Moq;

namespace BasePoint.Core.Testing
{
    public static class UnitOfWorkMockExtensions
    {
        public static Mock<IUnitOfWork> SetupSaveSuccess(this Mock<IUnitOfWork> unitOfWork)
        {
            unitOfWork.Setup(x => x.SaveChangesAsync()).ReturnsAsync(new UnitOfWorkResult(true, "Success"));

            return unitOfWork;
        }

        public static Mock<IUnitOfWork> SetupSaveFailure(this Mock<IUnitOfWork> unitOfWork, string message = "Save failed")
        {
            unitOfWork.Setup(x => x.SaveChangesAsync()).ReturnsAsync(new UnitOfWorkResult(false, message));

            return unitOfWork;
        }
    }
}
