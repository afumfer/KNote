using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.Tests.Helpers;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

namespace KNote.Tests.InProcessIntegrationTests;

/// <summary>
/// The chat room hub (ChatHub, ChatRoomHubContract): only for the Server's Staff users (token of the connection),
/// threads kept apart (a message only reaches the subscribers of its thread), messages saved in the thread's note in
/// the order they are sent, the online users of each thread, the general thread created once, and images (sent by
/// ChatRoomController, kept as resources of the thread's note, their urls relative in the note and absolute for the
/// clients).
/// </summary>
[TestClass]
public class ChatRoomHubInProcessTests
{
    private const string Password = "InProcess-Test-Password-1!";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private static KNoteWebApplicationFactory _factory = null!;
    private static HttpClient _adminClient = null!;
    private static string _staffAToken = null!;
    private static string _staffBToken = null!;
    private static string _guestToken = null!;
    private static string _staffAName = null!;
    private static string _staffBName = null!;

    [ClassInitialize]
    public static async Task ClassInitialize(TestContext context)
    {
        (_factory, _adminClient) = await InProcessTestHost.CreateAuthenticatedClientAsync();
        (_staffAName, _staffAToken) = await NewUserAsync("itest-chat-a-", nameof(EnumRoles.Staff));
        (_staffBName, _staffBToken) = await NewUserAsync("itest-chat-b-", nameof(EnumRoles.Staff));
        (_, _guestToken) = await NewUserAsync("itest-chat-g-", nameof(EnumRoles.Guest));
    }

    [ClassCleanup]
    public static async Task ClassCleanup()
    {
        _adminClient.Dispose();
        await _factory.DisposeAsync();
    }

    [TestMethod]
    public async Task Connecting_WithoutAToken_OrAsAGuest_IsRefused()
    {
        await using var anonymous = NewConnection(null);
        await using var guest = NewConnection(_guestToken);

        var noToken = await Assert.ThrowsAsync<HttpRequestException>(() => anonymous.StartAsync());
        var asGuest = await Assert.ThrowsAsync<HttpRequestException>(() => guest.StartAsync());

        Assert.AreEqual(HttpStatusCode.Unauthorized, noToken.StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, asGuest.StatusCode);
    }

    [TestMethod]
    public async Task TheToken_IsAlsoAcceptedInTheQueryString()
    {
        await using var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(_factory.Server.BaseAddress, $"chathub?access_token={_staffAToken}"), options =>
            {
                options.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
            })
            .Build();

        await connection.StartAsync();

        var threads = await connection.InvokeAsync<Result<List<ChatRoomThreadInfoDto>>>(ChatRoomHubContract.GetThreads);
        Assert.IsTrue(threads.IsValid, threads.ErrorMessage);
    }

    [TestMethod]
    public async Task AMessage_OnlyReachesTheSubscribersOfItsThread_AndEverybodyHearsOfTheActivity()
    {
        await using var a = await StartAsync(_staffAToken);
        await using var b = await StartAsync(_staffBToken);
        var threadOfA = await CreateThreadAsync(a, "Thread of A");
        var threadOfB = await CreateThreadAsync(b, "Thread of B");
        await SubscribeAsync(a, threadOfA.ThreadId);
        await SubscribeAsync(b, threadOfB.ThreadId);

        var receivedByA = Collect<ChatRoomMessageDto>(a, ChatRoomHubContract.MessageReceived);
        var receivedByB = Collect<ChatRoomMessageDto>(b, ChatRoomHubContract.MessageReceived);
        var activitySeenByB = Collect<ChatRoomThreadActivityDto>(b, ChatRoomHubContract.ThreadActivity);

        var sent = await a.InvokeAsync<Result<ChatRoomMessageDto>>(ChatRoomHubContract.SendMessage, threadOfA.ThreadId, "Only for A's thread");
        var sentToB = await b.InvokeAsync<Result<ChatRoomMessageDto>>(ChatRoomHubContract.SendMessage, threadOfB.ThreadId, "Only for B's thread");

        Assert.IsTrue(sent.IsValid, sent.ErrorMessage);
        Assert.IsTrue(sentToB.IsValid, sentToB.ErrorMessage);
        await WaitUntilAsync(() => receivedByA.Count == 1 && receivedByB.Count == 1 && activitySeenByB.Count >= 1);
        Assert.AreEqual(sent.Entity.MessageId, receivedByA.Single().MessageId);
        Assert.AreEqual(sentToB.Entity.MessageId, receivedByB.Single().MessageId);
        Assert.IsTrue(activitySeenByB.Any(e => e.ThreadId == threadOfA.ThreadId));
    }

    [TestMethod]
    public async Task FindThreads_LooksInTheMessages_OfThreadsNotFollowedToo()
    {
        await using var a = await StartAsync(_staffAToken);
        await using var b = await StartAsync(_staffBToken);
        var thread = await CreateThreadAsync(a, "To be found");
        await a.InvokeAsync<Result<ChatRoomMessageDto>>(ChatRoomHubContract.SendMessage, thread.ThreadId, "The xylophone is here");

        var found = await b.InvokeAsync<Result<List<Guid>>>(ChatRoomHubContract.FindThreads, "XYLOPHONE here");
        var nothing = await b.InvokeAsync<Result<List<Guid>>>(ChatRoomHubContract.FindThreads, " ");

        CollectionAssert.AreEqual(new[] { thread.ThreadId }, found.Entity);
        Assert.IsFalse(nothing.IsValid);
    }

    [TestMethod]
    public async Task AMethodTheServerDoesNotHave_IsToldApart()
    {
        await using var a = await StartAsync(_staffAToken);

        var missing = await Assert.ThrowsExactlyAsync<Microsoft.AspNetCore.SignalR.HubException>(() => a.InvokeAsync<Result<List<Guid>>>("FindThreadsOfAnotherVersion", "text"));

        Assert.IsTrue(ChatRoomHubContract.IsMissingMethod(missing.Message), missing.Message);
        Assert.IsFalse(ChatRoomHubContract.IsMissingMethod("You are not connected to the chat room."));
    }

    [TestMethod]
    public async Task Messages_AreSavedInTheThread_InTheOrderTheSubscribersReceiveThem_EvenWhenSentAtTheSameTime()
    {
        await using var a = await StartAsync(_staffAToken);
        await using var b = await StartAsync(_staffBToken);
        var thread = await CreateThreadAsync(a, "Busy thread");
        await SubscribeAsync(a, thread.ThreadId);
        var received = Collect<ChatRoomMessageDto>(a, ChatRoomHubContract.MessageReceived);

        var sends = Enumerable.Range(1, 10).SelectMany(i => new[]
        {
            a.InvokeAsync<Result<ChatRoomMessageDto>>(ChatRoomHubContract.SendMessage, thread.ThreadId, $"A {i}"),
            b.InvokeAsync<Result<ChatRoomMessageDto>>(ChatRoomHubContract.SendMessage, thread.ThreadId, $"B {i}")
        });
        var results = await Task.WhenAll(sends);

        Assert.IsTrue(results.All(r => r.IsValid), string.Join(" ", results.Select(r => r.ErrorMessage)));
        await WaitUntilAsync(() => received.Count == 20);

        await using var reader = await StartAsync(_staffBToken);
        var saved = await SubscribeAsync(reader, thread.ThreadId);
        Assert.AreEqual(20, saved.Messages.Count, "None lost.");
        CollectionAssert.AreEqual(received.Select(m => m.MessageId).ToList(), saved.Messages.Select(m => m.MessageId).ToList());
        CollectionAssert.AreEquivalent(new[] { _staffAName, _staffBName }, saved.Participants);
    }

    [TestMethod]
    public async Task TheOnlineUsersOfAThread_FollowItsSubscriptions_AndClosedConnections()
    {
        await using var a = await StartAsync(_staffAToken);
        var b = await StartAsync(_staffBToken);
        var thread = await CreateThreadAsync(a, "Who is here");
        var subscribedA = await SubscribeAsync(a, thread.ThreadId);
        var seenByA = Collect<ChatRoomOnlineUsersDto>(a, ChatRoomHubContract.OnlineUsersChanged);

        var subscribedB = await SubscribeAsync(b, thread.ThreadId);
        await WaitUntilAsync(() => seenByA.Count >= 1);
        await b.DisposeAsync();
        await WaitUntilAsync(() => seenByA.Count >= 2);

        Assert.AreEqual(1, subscribedA.OnlineUserNames.Count);
        Assert.AreEqual(2, subscribedB.OnlineUserNames.Count);
        CollectionAssert.AreEquivalent(subscribedB.OnlineUserNames, seenByA.First().UserNames);
        CollectionAssert.AreEqual(subscribedA.OnlineUserNames, seenByA.Last().UserNames);
    }

    [TestMethod]
    public async Task AfterUnsubscribing_NoMoreMessagesArrive()
    {
        await using var a = await StartAsync(_staffAToken);
        var thread = await CreateThreadAsync(a, "Left");
        await SubscribeAsync(a, thread.ThreadId);
        var received = Collect<ChatRoomMessageDto>(a, ChatRoomHubContract.MessageReceived);

        var unsubscribed = await a.InvokeAsync<Result>(ChatRoomHubContract.Unsubscribe, thread.ThreadId);
        var sent = await a.InvokeAsync<Result<ChatRoomMessageDto>>(ChatRoomHubContract.SendMessage, thread.ThreadId, "Nobody listening");

        Assert.IsTrue(unsubscribed.IsValid, unsubscribed.ErrorMessage);
        Assert.IsTrue(sent.IsValid, sent.ErrorMessage);
        await Task.Delay(300);
        Assert.AreEqual(0, received.Count);
    }

    [TestMethod]
    public async Task CreatingAThread_IsAnnouncedToEverybody_AndAWrongOneIsRefused()
    {
        await using var a = await StartAsync(_staffAToken);
        await using var b = await StartAsync(_staffBToken);
        var createdSeenByB = Collect<ChatRoomThreadInfoDto>(b, ChatRoomHubContract.ThreadCreated);

        var thread = await CreateThreadAsync(a, "Announced");
        var empty = await a.InvokeAsync<Result<ChatRoomThreadInfoDto>>(ChatRoomHubContract.CreateThread, " ");
        var notAThread = await a.InvokeAsync<Result<ChatRoomThreadDto>>(ChatRoomHubContract.Subscribe, Guid.NewGuid());

        await WaitUntilAsync(() => createdSeenByB.Any(t => t.ThreadId == thread.ThreadId));
        Assert.IsFalse(createdSeenByB.Single(t => t.ThreadId == thread.ThreadId).IsParticipant);
        Assert.IsFalse(empty.IsValid);
        Assert.IsFalse(notAThread.IsValid);
    }

    [TestMethod]
    public async Task TheGeneralThread_IsCreatedOnce_WhenAskedForAtTheSameTime()
    {
        await using var a = await StartAsync(_staffAToken);
        await using var b = await StartAsync(_staffBToken);

        var results = await Task.WhenAll(
            a.InvokeAsync<Result<ChatRoomThreadInfoDto>>(ChatRoomHubContract.GetGeneralThread),
            b.InvokeAsync<Result<ChatRoomThreadInfoDto>>(ChatRoomHubContract.GetGeneralThread),
            a.InvokeAsync<Result<ChatRoomThreadInfoDto>>(ChatRoomHubContract.GetGeneralThread));

        Assert.IsTrue(results.All(r => r.IsValid), string.Join(" ", results.Select(r => r.ErrorMessage)));
        Assert.AreEqual(1, results.Select(r => r.Entity.ThreadId).Distinct().Count());
        var threads = await a.InvokeAsync<Result<List<ChatRoomThreadInfoDto>>>(ChatRoomHubContract.GetThreads);
        Assert.AreEqual(1, threads.Entity.Count(t => t.Topic == KntConst.ChatRoomGeneralThreadTopic));
    }

    // A 1x1 PNG.
    private const string PngBase64 = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==";

    [TestMethod]
    public async Task AnImage_IsKeptAsAResourceOfTheThread_AndSentWithItsMarkdown_RelativeInTheNoteAndAbsoluteForTheClients()
    {
        await using var a = await StartAsync(_staffAToken);
        await using var b = await StartAsync(_staffBToken);
        var thread = await CreateThreadAsync(a, "With images");
        await SubscribeAsync(b, thread.ThreadId);
        var receivedByB = Collect<ChatRoomMessageDto>(b, ChatRoomHubContract.MessageReceived);
        using var http = HttpClientFor(_staffAToken);

        var httpRes = await http.PostAsJsonAsync(ChatRoomHubContract.ImagesPath(thread.ThreadId),
            new ChatRoomImageDto { FileName = "screen.png", ContentType = "image/png", ContentBase64 = PngBase64 });
        var image = await httpRes.Content.ReadFromJsonAsync<Result<ChatRoomImageDto>>();

        Assert.IsTrue(httpRes.IsSuccessStatusCode, image?.ErrorMessage);
        var absolutePrefix = $"{KNoteWebApplicationFactory.ResourcesRootUrl}/{KNoteWebApplicationFactory.ResourcesContainer}/";
        StringAssert.StartsWith(image!.Entity.Url, absolutePrefix);
        StringAssert.Contains(image.Entity.Markdown, $"]({absolutePrefix}");
        var relativePath = image.Entity.Url[(KNoteWebApplicationFactory.ResourcesRootUrl.Length + 1)..];
        Assert.IsTrue(File.Exists(Path.Combine(_factory.ResourcesFolder, relativePath)), "The file is in the host's resources.");

        var sent = await a.InvokeAsync<Result<ChatRoomMessageDto>>(ChatRoomHubContract.SendMessage, thread.ThreadId,
            $"Look:\n\n{image.Entity.Markdown}");

        Assert.IsTrue(sent.IsValid, sent.ErrorMessage);
        StringAssert.Contains(sent.Entity.Text, image.Entity.Url);
        await WaitUntilAsync(() => receivedByB.Count == 1);
        StringAssert.Contains(receivedByB.Single().Text, image.Entity.Url, "The subscribers get the absolute url.");

        await using var reader = await StartAsync(_staffBToken);
        var saved = await SubscribeAsync(reader, thread.ThreadId);
        StringAssert.Contains(saved.Messages.Single().Text, image.Entity.Url, "Also when the thread is read again.");

        var note = await ReadThreadNoteAsync(thread.ThreadId);
        StringAssert.Contains(note.Description, $"]({KNoteWebApplicationFactory.ResourcesContainer}/");
        Assert.IsFalse(note.Description.Contains(KNoteWebApplicationFactory.ResourcesRootUrl), "The note keeps the relative path, as note descriptions do.");
    }

    [TestMethod]
    public async Task SendingAnImage_AsAGuest_OrNotAnImage_IsRefused()
    {
        await using var a = await StartAsync(_staffAToken);
        var thread = await CreateThreadAsync(a, "Refused images");
        using var asGuest = HttpClientFor(_guestToken);
        using var asStaff = HttpClientFor(_staffAToken);

        var guestRes = await asGuest.PostAsJsonAsync(ChatRoomHubContract.ImagesPath(thread.ThreadId),
            new ChatRoomImageDto { FileName = "a.png", ContentType = "image/png", ContentBase64 = PngBase64 });
        var pdfRes = await asStaff.PostAsJsonAsync(ChatRoomHubContract.ImagesPath(thread.ThreadId),
            new ChatRoomImageDto { FileName = "a.pdf", ContentType = "application/pdf", ContentBase64 = PngBase64 });
        var pdf = await pdfRes.Content.ReadFromJsonAsync<Result<ChatRoomImageDto>>();

        Assert.AreEqual(HttpStatusCode.Forbidden, guestRes.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, pdfRes.StatusCode);
        Assert.IsFalse(pdf!.IsValid);
        StringAssert.Contains(pdf.ErrorMessage, "Only images");
    }

    #region Helpers

    private static HttpClient HttpClientFor(string token)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("bearer", token);
        return client;
    }

    // The thread's note as the host's database keeps it (the Server rewrites the urls when it gives it).
    private static async Task<NoteDto> ReadThreadNoteAsync(Guid threadId)
    {
        using var repository = KntRepositoryFactory.Create(new RepositoryRef
        {
            Orm = "EntityFramework",
            Provider = "Microsoft.Data.Sqlite",
            ConnectionString = $"Data Source={_factory.DatabaseFilePath}"
        });
        var res = await repository.Notes.GetAsync(threadId);
        Assert.IsTrue(res.IsValid, res.ErrorMessage);
        return res.Entity;
    }

    // A user registered and given the role by the class' Admin, signed in again for a token with that role.
    private static async Task<(string UserName, string Token)> NewUserAsync(string prefix, string role)
    {
        var userName = $"{prefix}{Guid.NewGuid():N}"[..24];
        var registerRes = await _adminClient.PostAsJsonAsync("api/users/register", new UserRegisterDto
        {
            UserName = userName,
            EMail = $"{Guid.NewGuid():N}@knote.tests",
            FullName = userName,
            Password = Password
        });
        registerRes.EnsureSuccessStatusCode();
        var registered = await registerRes.Content.ReadFromJsonAsync<UserTokenDto>();

        var user = (await _adminClient.GetFromJsonAsync<Result<UserDto>>($"api/users/{registered!.uid}"))!.Entity;
        user.RoleDefinition = role;
        (await _adminClient.PutAsJsonAsync("api/users", user)).EnsureSuccessStatusCode();

        var loginRes = await _adminClient.PostAsJsonAsync("api/users/login", new UserCredentialsDto { UserName = userName, Password = Password });
        loginRes.EnsureSuccessStatusCode();
        return (userName, (await loginRes.Content.ReadFromJsonAsync<UserTokenDto>())!.token);
    }

    private static HubConnection NewConnection(string? token) =>
        new HubConnectionBuilder()
            .WithUrl(new Uri(_factory.Server.BaseAddress, "chathub"), options =>
            {
                options.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                // The test server has no WebSockets for the SignalR client.
                options.Transports = HttpTransportType.LongPolling;
                if (token != null)
                    options.AccessTokenProvider = () => Task.FromResult<string?>(token);
            })
            .Build();

    private static async Task<HubConnection> StartAsync(string token)
    {
        var connection = NewConnection(token);
        await connection.StartAsync();
        return connection;
    }

    private static async Task<ChatRoomThreadDto> CreateThreadAsync(HubConnection connection, string topic)
    {
        var res = await connection.InvokeAsync<Result<ChatRoomThreadInfoDto>>(ChatRoomHubContract.CreateThread, topic);
        Assert.IsTrue(res.IsValid, res.ErrorMessage);
        Assert.IsTrue(res.Entity.IsParticipant);

        // Read through a subscription, left at once: each test subscribes the connections it needs.
        var thread = await connection.InvokeAsync<Result<ChatRoomThreadDto>>(ChatRoomHubContract.Subscribe, res.Entity.ThreadId);
        Assert.IsTrue(thread.IsValid, thread.ErrorMessage);
        await connection.InvokeAsync<Result>(ChatRoomHubContract.Unsubscribe, res.Entity.ThreadId);
        return thread.Entity;
    }

    private static async Task<ChatRoomThreadDto> SubscribeAsync(HubConnection connection, Guid threadId)
    {
        var res = await connection.InvokeAsync<Result<ChatRoomThreadDto>>(ChatRoomHubContract.Subscribe, threadId);
        Assert.IsTrue(res.IsValid, res.ErrorMessage);
        return res.Entity;
    }

    private static ConcurrentQueue<T> Collect<T>(HubConnection connection, string method)
    {
        var received = new ConcurrentQueue<T>();
        connection.On<T>(method, received.Enqueue);
        return received;
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + Timeout;
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
                Assert.Fail("Timed out waiting for the hub.");
            await Task.Delay(20);
        }
    }

    #endregion
}
