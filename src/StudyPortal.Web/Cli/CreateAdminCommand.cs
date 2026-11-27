using System.Text;

using Microsoft.AspNetCore.Identity;

using StudyPortal.Infrastructure.Identity;

namespace StudyPortal.Web.Cli;

/// <summary>
/// `dotnet run -- create-admin you@example.com` (or `./StudyPortal.Web create-admin …` on the server).
/// There is no sign-up page: staff accounts are only created from the command line.
/// </summary>
internal static class CreateAdminCommand
{
    public static async Task<int> RunAsync(IServiceProvider services, string email)
    {
        await using var scope = services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

        if (await users.FindByEmailAsync(email) is not null)
        {
            await Console.Error.WriteLineAsync($"A user with the email {email} already exists.");
            return 1;
        }

        var password = ReadPassword("Password (min 12 characters): ");
        if (password != ReadPassword("Confirm password: "))
        {
            await Console.Error.WriteLineAsync("Passwords don't match.");
            return 1;
        }

        var user = new AppUser { UserName = email, Email = email, EmailConfirmed = true };
        var result = await users.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                await Console.Error.WriteLineAsync(error.Description);
            }

            return 1;
        }

        Console.WriteLine($"Created {email}. Sign in at /admin/login; you'll be asked to set up an authenticator app.");
        return 0;
    }

    /// <summary>Reads a line without echoing it. Falls back to a plain read when input is piped.</summary>
    private static string ReadPassword(string prompt)
    {
        Console.Write(prompt);
        if (Console.IsInputRedirected)
        {
            return Console.ReadLine() ?? string.Empty;
        }

        var buffer = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                break;
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (buffer.Length > 0)
                {
                    buffer.Length--;
                }

                continue;
            }

            if (!char.IsControl(key.KeyChar))
            {
                buffer.Append(key.KeyChar);
            }
        }

        Console.WriteLine();
        return buffer.ToString();
    }
}
