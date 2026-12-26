namespace Wardline;

/// <summary>A boss that a parried shot hurts when it flies back.</summary>
public interface IReflectable : IStrikeable
{
    /// <summary>A parried shot arriving.</summary>
    void TakeReflected(float damage);
}
