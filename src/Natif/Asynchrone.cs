using System;
using System.Threading;
using Windows.Foundation;

namespace Design.Natif
{
    // Attend une opération WinRT pendant un temps limité. Rend une valeur par défaut si elle échoue ou
    // dépasse le délai, et l'annule dans ce cas.
    public static class Asynchrone
    {
        public static T Attendre<T>(IAsyncOperation<T> op, int ms)
        {
            if (op == null) return default(T);
            if (op.Status == AsyncStatus.Started)
                using (var fini = new ManualResetEvent(false))
                {
                    op.Completed = delegate { try { fini.Set(); } catch (ObjectDisposedException) { } };
                    if (op.Status == AsyncStatus.Started && !fini.WaitOne(ms))
                    {
                        try { op.Cancel(); } catch (Exception) { }
                        return default(T);
                    }
                }
            return op.Status == AsyncStatus.Completed ? op.GetResults() : default(T);
        }
    }
}
