using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;

namespace HungerGames.Updater
{
    public sealed class Downloader : IDisposable
    {
        private readonly HttpClient _http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };

        public Downloader()
        {
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("HungerGames-TABG");
        }

        /// <summary>Null when the address doesn't exist.</summary>
        public byte[] Get(string url, Action<long> received = null)
        {
            for (int attempt = 1; ; attempt++)
            {
                long counted = 0;
                try
                {
                    return Once(url, n => { counted += n; received?.Invoke(n); });
                }
                catch (Exception e) when (e is HttpRequestException || e is IOException || e is OperationCanceledException || e is WebException)
                {
                    received?.Invoke(-counted);
                    if (attempt == 3)
                        throw new UserException("Не вдалося завантажити файли. Перевір інтернет і спробуй ще раз.\n" + (e.InnerException ?? e).Message, e);
                    Thread.Sleep(1000 * attempt);
                }
            }
        }

        private byte[] Once(string url, Action<long> received)
        {
            using (HttpResponseMessage response = _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult())
            {
                if (response.StatusCode == HttpStatusCode.NotFound)
                    return null;
                response.EnsureSuccessStatusCode();
                using (Stream stream = response.Content.ReadAsStreamAsync().GetAwaiter().GetResult())
                using (var memory = new MemoryStream())
                {
                    var buffer = new byte[81920];
                    while (true)
                    {
                        // HttpClient's own timeout ends with the headers; this one catches a stalled download.
                        using (var stalled = new CancellationTokenSource(TimeSpan.FromSeconds(60)))
                        using (stalled.Token.Register(response.Dispose))
                        {
                            int n;
                            try
                            {
                                n = stream.Read(buffer, 0, buffer.Length);
                            }
                            catch (ObjectDisposedException e)
                            {
                                throw new IOException("З'єднання зависло.", e);
                            }
                            if (n == 0)
                                break;
                            memory.Write(buffer, 0, n);
                            received(n);
                        }
                    }
                    long? length = response.Content.Headers.ContentLength;
                    if (length != null && length != memory.Length)
                        throw new IOException("Файл завантажився не повністю.");
                    return memory.ToArray();
                }
            }
        }

        public void Dispose() => _http.Dispose();
    }
}
