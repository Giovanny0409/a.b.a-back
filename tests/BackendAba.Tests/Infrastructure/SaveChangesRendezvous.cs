using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace BackendAba.Tests.Infrastructure;

/// <summary>
/// Simula dos operaciones al mismo tiempo sin depender de la suerte: los primeros <c>participants</c>
/// <c>SaveChanges</c> esperan a que lleguen todos antes de escribir. Como cada operación lee antes de
/// guardar, todas leen la base antes de que cualquiera escriba. Los <c>SaveChanges</c> posteriores pasan
/// sin esperar. No hace nada hasta <see cref="Arm"/>, para no detener la siembra ni la preparación.
/// </summary>
public sealed class SaveChangesRendezvous(int participants) : SaveChangesInterceptor
{
    private readonly Barrier barrier = new(participants);
    private int arrivals;
    private volatile bool armed;

    public void Arm() => armed = true;

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (armed && Interlocked.Increment(ref arrivals) <= participants &&
            !barrier.SignalAndWait(TimeSpan.FromSeconds(10)))
        {
            throw new TimeoutException("La otra operación no llegó a guardar.");
        }

        return result;
    }
}
