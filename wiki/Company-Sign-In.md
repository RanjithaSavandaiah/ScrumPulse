# Company sign-in

People can sign in with the account of their company, over OpenID Connect. It is off until it is configured. Until then, the app shows nothing of it and has no address for it. Join codes, the PIN and personal codes keep working next to it.

This was tested against a simulated sign-in server, not yet against a real Microsoft Entra ID.

## What it does

The email address of the account is compared with the **Work email** on the team roster.

| Who | Gets |
|---|---|
| On the roster of a squad | A session for that squad, and their own 1:1 reviews without a personal code |
| On the roster of several squads | The squad that was open last. For another one, enter its join code |
| Not on a roster, or twice on the same one | No session, and a message that says so |

Everybody starts as a developer, whatever the role on the roster is, because every member can add people there. Two things make somebody a Scrum Master: the PIN, as before, or the role `ScrumMaster` given by IT. Like the PIN, that role opens all squads.

## Setting it up in Microsoft Entra ID

IT does this once:

1. Register an application, for **accounts in this organizational directory only**.
2. Add the redirect address `https://<address of ScrumPulse>/signin-oidc`, of the type **Web**.
3. Create a client secret, and note when it expires.
4. Under **Token configuration**, add the optional claim `email` to the ID token.
5. For Scrum Masters, create an app role with the value `ScrumMaster` and assign the people. Optional.
6. To decide who may sign in at all, turn on **Assignment required** and assign people or groups. Optional.

Then set these variables on the server and restart it:

| Variable | Value |
|---|---|
| `Sso__Authority` | `https://login.microsoftonline.com/<tenant id>/v2.0` |
| `Sso__ClientId` | Application (client) ID |
| `Sso__ClientSecret` | The client secret |
| `Sso__Name` | Text on the button after "Sign in with your". `company account` by default |

When something is missing or not safe, sign-in stays off and the log says why. An authority for all companies, such as `common`, is refused, because anybody could then bring an account with any address.

Last, a Scrum Master enters the work email of each person on the **Team Roster**.

## Turning it off

Remove the variables and restart. People who are signed in stay so for at most 12 hours.

## Good to know

- Signing out ends the session in ScrumPulse, not the one at the company. On a shared computer, sign out there too.
- When somebody leaves the company, the account stops working for new sign-ins. A session that is open ends within 12 hours. Remove the person from the roster too, which closes their 1:1 reviews at once.
- With several copies of the app behind a load balancer, one visitor has to stay on the same copy while signing in, or the copies have to share their [data protection keys](https://learn.microsoft.com/aspnet/core/security/data-protection/configuration/overview).
