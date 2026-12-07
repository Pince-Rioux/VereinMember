# Membership Registration and Invitation Flow

VereinMember owns the membership account and email flow. Hosting sites can
provide their own authentication cookie configuration, but the library's
`MembershipUser` accounts and roles are independent of host or CMS accounts.

## Self-registration

1. A visitor opens `/Membership/Register` and submits member details and the
   required membership and payment consents.
2. The library validates and stores the membership record, then creates an
   invitation with a time-limited, single-use token.
3. The library builds the activation link from `Membership:PublicBaseUrl` and
   sends it through the configured `MembershipMail` sender.
4. The visitor sees a registration confirmation. Mail delivery failures are
   reported separately; the created membership is not submitted again.

## Invitation activation

1. The recipient opens `/Membership/Activate?token=...`.
2. The library validates the token and shows the membership email and name.
3. The recipient sets and confirms a password. VereinMember creates or updates
   its own ASP.NET Core Identity account and consumes the invitation token.
4. The member can then sign in through `/Membership/Login`.

The activation URL uses the configured trusted origin, not the incoming request
host. Resending an invitation invalidates previous pending links. Activation
links are not password-reset links.

## Host integration

The host registers `AddVereinMember`, configures the authentication scheme and
middleware, and serves the RCL's Razor Pages and static web assets. No host
Identity integration or host mail service is required. ClubSite may host the
library as one optional ASP.NET Core integration.
