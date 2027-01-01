using System.Net;
using System.Net.Http.Headers;
using WoD.Sdk.Beta.Be.Foundation.Time;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Sends one request through a route and reads its reply whole, decoded and within the size limit.</summary>
internal sealed class FetchRouteClient(
    SourceFetchOptions options,
    IChallengeDetector challenges,
    IUtcClock clock)
{
    /// <summary>Builds the request a route sends, as the fetch identifies itself, with the caller's own headers.</summary>
    /// <param name="uri">The URL to ask for.</param>
    /// <param name="route">The route, whose cookies are sent.</param>
    /// <param name="method">The method.</param>
    /// <param name="original">The caller's request, whose headers are kept; null for <c>robots.txt</c>.</param>
    /// <param name="validators">The validators that make the request conditional, when any are kept.</param>
    internal HttpRequestMessage CreateMessage(
        Uri uri,
        IFetchTransportLease route,
        HttpMethod method,
        HttpRequestMessage? original,
        ResponseValidators? validators)
    {
        var message = new HttpRequestMessage(method, uri) { Version = HttpVersion.Version11, VersionPolicy = HttpVersionPolicy.RequestVersionOrLower };
        if (original is not null)
        {
            foreach (var header in original.Headers)
                if (!header.Key.Equals("User-Agent", StringComparison.OrdinalIgnoreCase)
                    && !header.Key.Equals("Cookie", StringComparison.OrdinalIgnoreCase)
                    && !header.Key.Equals("Host", StringComparison.OrdinalIgnoreCase))
                    message.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }
        message.Headers.UserAgent.ParseAdd(options.UserAgent);
        message.Headers.AcceptEncoding.Clear();
        foreach (string encoding in ContentDecoder.Requested)
            message.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue(encoding));
        if (validators?.ETag is { } etag && !message.Headers.Contains("If-None-Match"))
            message.Headers.TryAddWithoutValidation("If-None-Match", etag);
        if (validators?.LastModified is { } modified && message.Headers.IfModifiedSince is null)
            message.Headers.IfModifiedSince = modified;
        if (route.Cookies?.GetCookieHeader(uri) is { Length: > 0 } cookieHeader)
            message.Headers.TryAddWithoutValidation("Cookie", cookieHeader);

        return message;
    }

    /// <summary>Gets the policy that may stop reading a page's body early; null when its whole body is read.</summary>
    internal static IFetchHtmlPrefixPolicy? PrefixPolicy(HttpRequestMessage request, Uri uri)
    {
        return request.Method == HttpMethod.Get
            && request.Options.TryGetValue(SourceFetchMetadata.RequestKey, out var policy)
            && policy.HtmlPrefixPolicy is { } prefix && prefix.IsPrefixAllowed(uri) ? prefix : null;
    }

    /// <summary>Sends a request and reads its reply; the counters show it unanswered until the reply is read.</summary>
    /// <returns>The reply with its decoded body in memory, or without one when only its status could be read.</returns>
    internal async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage message,
        Uri uri,
        IFetchTransportLease route,
        HttpMethod method,
        IFetchHtmlPrefixPolicy? prefixPolicy,
        FetchResourceUsageCounters counters,
        CancellationToken cancellationToken)
    {
        counters.Requests++;
        counters.SentAt = clock.GetTimestamp();
        HttpResponseMessage response = await route.Client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

        try
        {
            KeepCookies(route, uri, response);

            if (method != HttpMethod.Head && response.Content.Headers.ContentLength > options.MaximumResponseBytes)
                throw new ResponseTooLargeException();

            using var buffer = new MemoryStream();
            await using var wire = new MeteredStream(await response.Content.ReadAsStreamAsync(cancellationToken), counters);
            ContentDecoder? decoder = OpenDecoder(response, method, wire);
            bool stoppedEarly = await ReadBodyAsync(response, uri, wire, decoder, CanReadPrefix(route, response) ? prefixPolicy : null, buffer, cancellationToken);

            var content = new ByteArrayContent(buffer.ToArray());
            foreach (var header in response.Content.Headers)
                if (decoder is null && !stoppedEarly || !header.Key.Equals("Content-Encoding", StringComparison.OrdinalIgnoreCase)
                    && !header.Key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
                    content.Headers.TryAddWithoutValidation(header.Key, header.Value);
            Answer(response, content, message, counters);
            if (stoppedEarly)
                message.Options.Set(SourceFetchMetadata.BodyPrefixKey, true);

            return response;
        }
        // A refusal and a server error's wait are told by status and headers, so a body that cannot be read hides neither.
        catch (Exception error) when (error is ResponseDecodeException or ResponseTooLargeException or IOException or HttpRequestException
            && (response.FindChallenge(challenges, uri, uri, []) is not null || (int)response.StatusCode >= 500 && response.RetryAfter(clock.UtcNow) is not null))
        {
            Answer(response, new ByteArrayContent([]), message, counters);

            return response;
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    /// <summary>Gets the page a reply stands for: its own body, or for a 304 the kept one, within the size limit.</summary>
    internal async Task<byte[]> ReadPageAsync(
        HttpResponseMessage response,
        ResponseValidators? validators,
        CancellationToken cancellationToken)
    {
        byte[] body = await response.Content.ReadAsByteArrayAsync(cancellationToken);

        if ((int)response.StatusCode != 304 || validators?.Body is not { } kept)
            return body;

        if (kept.Length > options.MaximumResponseBytes)
        {
            response.Dispose();
            throw new ResponseTooLargeException();
        }

        response.Content.Dispose();
        response.Content = new ByteArrayContent(kept);
        if (MediaTypeHeaderValue.TryParse(validators.ContentType, out var contentType))
            response.Content.Headers.ContentType = contentType;

        return kept;
    }

    /// <summary>Gives the reply its read body and marks its request as answered.</summary>
    private static void Answer(
        HttpResponseMessage response,
        HttpContent content,
        HttpRequestMessage message,
        FetchResourceUsageCounters counters)
    {
        response.Content.Dispose();
        response.Content = content;
        response.RequestMessage = message;
        counters.SentAt = null;
    }

    private static void KeepCookies(
        IFetchTransportLease route,
        Uri uri,
        HttpResponseMessage response)
    {
        if (route.Cookies is not { } sessionCookies || !response.Headers.TryGetValues("Set-Cookie", out var setCookies))
            return;

        foreach (string value in setCookies)
        {
            try { sessionCookies.SetCookies(uri, value); }
            catch (CookieException) { /* A malformed anonymous cookie cannot make a page unreadable. */ }
        }
    }

    /// <summary>Tells whether the reply is UTF-8 HTML on a route that can abandon the rest of its body.</summary>
    private static bool CanReadPrefix(IFetchTransportLease route, HttpResponseMessage response)
    {
        MediaTypeHeaderValue? contentType = response.Content.Headers.ContentType;
        string? charset = contentType?.CharSet?.Trim('"');

        return route.CanStopBodyEarly && response.StatusCode == HttpStatusCode.OK
            && string.Equals(contentType?.MediaType, "text/html", StringComparison.OrdinalIgnoreCase)
            && (charset is null || charset.Equals("utf-8", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Opens the decoder the body needs; null when it is sent as it is.</summary>
    private static ContentDecoder? OpenDecoder(
        HttpResponseMessage response,
        HttpMethod method,
        MeteredStream wire)
    {
        // A reply without a body (HEAD, 204, 205, 304) can name an encoding it does not use.
        bool hasBody = method != HttpMethod.Head
            && response.StatusCode is not (HttpStatusCode.NoContent or HttpStatusCode.ResetContent or HttpStatusCode.NotModified);
        ContentDecoder? decoder = null;

        if (hasBody && !ContentDecoder.TryOpen(response.Content.Headers, wire, out decoder))
            throw new ResponseDecodeException();

        return decoder;
    }

    /// <summary>Reads the body into the buffer until its end, its limit or where the prefix policy has enough.</summary>
    /// <returns>Whether the prefix policy stopped the read before the body's end.</returns>
    private async Task<bool> ReadBodyAsync(
        HttpResponseMessage response,
        Uri uri,
        MeteredStream wire,
        ContentDecoder? decoder,
        IFetchHtmlPrefixPolicy? htmlPrefix,
        MemoryStream buffer,
        CancellationToken cancellationToken)
    {
        Stream source = decoder?.Stream ?? wire;
        byte[] chunk = new byte[8192];

        try
        {
            while (true)
            {
                int read;

                try
                {
                    read = await source.ReadAsync(chunk, cancellationToken);
                }
                catch (Exception error) when (decoder is not null && (error is InvalidDataException
                    || error is InvalidOperationException and not ObjectDisposedException))
                {
                    throw new ResponseDecodeException();
                }

                if (read == 0)
                    break;
                // The limit is on decoded bytes, so a small body that inflates past it stops here.
                if (buffer.Length + read > options.MaximumResponseBytes)
                    throw new ResponseTooLargeException();

                int previousLength = (int)buffer.Length;
                buffer.Write(chunk, 0, read);

                // Keep the full challenge probe available unless the declared wire length has arrived.
                if (htmlPrefix is not null && buffer.Length >= SourceResponseExtensions.ChallengeBodyBytes
                    && (response.Content.Headers.ContentLength is not { } wireLength || wire.Total < wireLength)
                    && htmlPrefix.ShouldStopReading(uri, buffer.GetBuffer().AsSpan(0, (int)buffer.Length),
                        previousLength < SourceResponseExtensions.ChallengeBodyBytes ? 0 : previousLength))
                    return true;
            }
            if (decoder is not null)
            {
                await DrainAsync(wire, chunk, cancellationToken);

                if (!decoder.IsComplete(buffer.Length))
                    throw new ResponseDecodeException();
            }

            return false;
        }
        finally
        {
            if (decoder is not null)
                await decoder.DisposeAsync();
        }
    }

    /// <summary>Reads what a decoder left on the wire, so every wire byte is metered.</summary>
    private async Task DrainAsync(
        MeteredStream wire,
        byte[] sink,
        CancellationToken cancellationToken)
    {
        long drained = 0;
        while (drained <= options.MaximumResponseBytes)
        {
            int read = await wire.ReadAsync(sink, cancellationToken);

            if (read == 0)
                break;

            drained += read;
        }
    }
}
