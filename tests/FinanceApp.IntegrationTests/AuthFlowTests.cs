using System.Net;
using FluentAssertions;

namespace FinanceApp.IntegrationTests;

/// <summary>
/// Phase 2: FR-AUTH-1..7 against the real HTTP pipeline (API-1..11).
/// Acceptance criterion 5 (pending user cannot log in, then can after approval) lives here.
/// </summary>
public sealed class AuthFlowTests
{
    [Fact]
    public async Task Creating_a_workspace_returns_tokens_and_an_active_host()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var session = await ApiHelpers.CreateWorkspaceAsync(client);

        session.AccessToken.Should().NotBeNullOrWhiteSpace();
        session.RefreshToken.Should().NotBeNullOrWhiteSpace();
        session.WorkspaceCode.Should().Be("NILETRADIN");
        session.User.Role.Should().Be("Host");
        session.User.Status.Should().Be("Active");
    }

    [Fact]
    public async Task Pending_user_cannot_login_until_an_admin_approves()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(client);

        var pending = await ApiHelpers.RequestAccessAsync(client, host.WorkspaceCode, "staff@nile.test");

        var blocked = await ApiHelpers.PostAsync(client, "/api/v1/auth/login", new
        {
            workspaceCode = host.WorkspaceCode,
            email = "staff@nile.test",
            password = "Passw0rd!",
        });
        blocked.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ApiHelpers.ReadErrorAsync(blocked)).Code.Should().Be("USER_PENDING_APPROVAL");

        var approve = await ApiHelpers.PostAsync(
            client,
            $"/api/v1/users/{pending.User.Id}/approve",
            new { role = "Staff" },
            host.AccessToken);
        approve.StatusCode.Should().Be(HttpStatusCode.OK);

        var session = await ApiHelpers.LoginAsync(client, host.WorkspaceCode, "staff@nile.test", "Passw0rd!");
        session.User.Role.Should().Be("Staff");
        session.User.Status.Should().Be("Active");
        session.AccessToken.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Rejected_user_cannot_login_and_sees_the_rejection_code()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(client);
        var pending = await ApiHelpers.RequestAccessAsync(client, host.WorkspaceCode);

        var reject = await ApiHelpers.PostAsync(
            client,
            $"/api/v1/users/{pending.User.Id}/reject",
            new { reason = "Not part of this team" },
            host.AccessToken);

        reject.StatusCode.Should().Be(HttpStatusCode.OK);

        var login = await ApiHelpers.PostAsync(client, "/api/v1/auth/login", new
        {
            workspaceCode = host.WorkspaceCode,
            email = "staff@nile.test",
            password = "Passw0rd!",
        });

        login.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ApiHelpers.ReadErrorAsync(login)).Code.Should().Be("USER_REJECTED");
    }

    [Fact]
    public async Task Five_failed_attempts_lock_the_account()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(client);

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var failed = await ApiHelpers.PostAsync(client, "/api/v1/auth/login", new
            {
                workspaceCode = host.WorkspaceCode,
                email = "owner@nile.test",
                password = "wrong-password",
            });
            failed.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        var locked = await ApiHelpers.PostAsync(client, "/api/v1/auth/login", new
        {
            workspaceCode = host.WorkspaceCode,
            email = "owner@nile.test",
            password = "Passw0rd!",
        });

        locked.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ApiHelpers.ReadErrorAsync(locked)).Code.Should().Be("ACCOUNT_LOCKED");
    }

    [Fact]
    public async Task Refresh_rotates_the_token_and_invalidates_the_old_one()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(client);

        var refreshed = await ApiHelpers.PostAsync(client, "/api/v1/auth/refresh", new { refreshToken = host.RefreshToken });
        refreshed.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await ApiHelpers.ReadAsync<AuthResult>(refreshed);
        body.AccessToken.Should().NotBe(host.AccessToken);
        body.RefreshToken.Should().NotBe(host.RefreshToken);

        var reused = await ApiHelpers.PostAsync(client, "/api/v1/auth/refresh", new { refreshToken = host.RefreshToken });
        reused.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await ApiHelpers.ReadErrorAsync(reused)).Code.Should().Be("INVALID_TOKEN");
    }

    [Fact]
    public async Task Logout_revokes_the_refresh_token()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(client);

        var logout = await ApiHelpers.PostAsync(
            client,
            "/api/v1/auth/logout",
            new { refreshToken = host.RefreshToken },
            host.AccessToken);
        logout.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var refresh = await ApiHelpers.PostAsync(client, "/api/v1/auth/refresh", new { refreshToken = host.RefreshToken });
        refresh.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Duplicate_email_in_a_workspace_is_refused()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(client);

        await ApiHelpers.RequestAccessAsync(client, host.WorkspaceCode, "staff@nile.test");
        var duplicate = await ApiHelpers.PostAsync(client, "/api/v1/auth/request-access", new
        {
            workspaceCode = host.WorkspaceCode,
            fullName = "Another Person",
            email = "staff@nile.test",
            password = "Passw0rd!",
        });

        duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ApiHelpers.ReadErrorAsync(duplicate)).Code.Should().Be("EMAIL_ALREADY_USED");
    }

    [Fact]
    public async Task Staff_cannot_manage_members()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(client);

        var created = await ApiHelpers.PostAsync(client, "/api/v1/users", new
        {
            fullName = "Sara Staff",
            email = "sara@nile.test",
            password = "Passw0rd!",
            role = "Staff",
        }, host.AccessToken);
        created.StatusCode.Should().Be(HttpStatusCode.Created);

        var staff = await ApiHelpers.LoginAsync(client, host.WorkspaceCode, "sara@nile.test", "Passw0rd!");
        var forbidden = await ApiHelpers.GetAsync(client, "/api/v1/users", staff.AccessToken);

        forbidden.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Member_lists_are_isolated_between_workspaces()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var alpha = await ApiHelpers.CreateWorkspaceAsync(client, "Alpha Trading", "alpha@x.test");
        var beta = await ApiHelpers.CreateWorkspaceAsync(client, "Beta Trading", "beta@x.test");

        var users = await ApiHelpers.GetAsync(client, "/api/v1/users", alpha.AccessToken);
        var list = await ApiHelpers.ReadAsync<List<UserSummary>>(users);

        list.Should().ContainSingle();
        list[0].Email.Should().Be("alpha@x.test");
        list.Should().NotContain(u => u.Email == "beta@x.test");

        // The other workspace's credentials are useless against this workspace code (acceptance criterion 7).
        var crossLogin = await ApiHelpers.PostAsync(client, "/api/v1/auth/login", new
        {
            workspaceCode = alpha.WorkspaceCode,
            email = "beta@x.test",
            password = "Passw0rd!",
        });
        crossLogin.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        beta.User.Role.Should().Be("Host");
    }

    [Fact]
    public async Task The_host_cannot_be_disabled()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(client);

        var disable = await ApiHelpers.PatchAsync(
            client,
            $"/api/v1/users/{host.User.Id}",
            new { isActive = false },
            host.AccessToken);

        disable.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await ApiHelpers.ReadErrorAsync(disable)).Code.Should().Be("HOST_CANNOT_BE_DISABLED");
    }

    [Fact]
    public async Task Validation_errors_follow_the_documented_envelope()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var response = await ApiHelpers.PostAsync(client, "/api/v1/auth/workspaces", new
        {
            workspaceName = "Short Password Co",
            fullName = "Host User",
            email = "owner@short.test",
            password = "123",
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var error = await ApiHelpers.ReadErrorAsync(response);
        error.Code.Should().Be("VALIDATION_FAILED");

        var payload = await response.Content.ReadAsStringAsync();
        payload.Should().Contain("password");
    }

    [Fact]
    public async Task Error_messages_are_localized_for_arabic_clients()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(client);
        await ApiHelpers.RequestAccessAsync(client, host.WorkspaceCode, "staff@ar.test");

        var response = await ApiHelpers.PostAsync(
            client,
            "/api/v1/auth/login",
            new { workspaceCode = host.WorkspaceCode, email = "staff@ar.test", password = "Passw0rd!" },
            language: "ar");

        var error = await ApiHelpers.ReadErrorAsync(response);
        error.Code.Should().Be("USER_PENDING_APPROVAL");
        error.Message.Should().MatchRegex("[\u0600-\u06FF]");
    }
}
