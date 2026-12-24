namespace BasePoint.Core.Domain.Entities
{
    /// <summary>Entity that can be activated and inactivated. It is created active.</summary>
    public abstract class ActivatableEntity : BaseEntity
    {
        public virtual bool IsActive { get; protected set; } = true;

        // Virtual, so that on a loaded entity (a proxy) they run on the real one. The setter is protected, and the
        // proxy does not intercept it: the state has to be set here.
        public virtual void Activate()
        {
            if (IsActive)
                return;

            IsActive = true;

            SetStateAsUpdated();
        }

        public virtual void Inactivate()
        {
            if (!IsActive)
                return;

            IsActive = false;

            SetStateAsUpdated();
        }
    }
}
