namespace FWF.Core
{
    /// <summary>Anything a creature or hazard can hurt.</summary>
    public interface IDamageable
    {
        /// <summary>Takes one hit.</summary>
        void Hit();
    }
}
