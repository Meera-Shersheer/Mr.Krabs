using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controllers;

[AllowAnonymous]
[ApiController]
[Route("api/policies")]
public sealed class PoliciesController : ControllerBase
{
    // These pages explain the app and do not include anyone's account data.
    [HttpGet("privacy")]
    public ContentResult Privacy() => Content("""
        Privacy Policy

        This policy explains what information Penny collects, how we use and share it, and what you can do with your data.

        Information we collect

        Penny collects the information you provide for your account, such as your name and email address. We store the financial information you enter, including transactions, categories, budgets, savings goals and contributions. We also keep records of your workspace memberships, invitations, notifications and data requests.

        How we use information

        We use this information to manage your account, show balances and spending trends, track budgets and savings goals, and produce reports. We also use it to manage workspace access, send account messages and handle data requests.

        Storage and security

        Penny stores your account information and saved records so you can access them when you sign in. We use authentication and access controls to help protect your information. Keep your password and downloaded reports private. Enter only the personal information you need for your records.

        Sharing and third parties

        Members of an organization workspace can see shared records according to their permissions. Administrators can see the details needed to review a data request. The report itself is available only to the person who requested it.

        Penny uses an email service to send account messages, including decisions on data requests and account deletion confirmations. The email service receives the recipient’s address and the message it delivers. You download reports from your signed-in Penny account.

        Your privacy rights

        You can view your account information and the records your workspace permissions allow you to see. You can request a copy of your personal financial records in supported file formats. You can also request a separate, readable report of your personal data.

        Both requests require administrator approval. Each approval lets you download the requested file once within 24 hours of approval, unless the approval is withdrawn sooner. Dashboard reports follow your workspace permissions and do not require a separate approval.

        Retention and deletion

        Signing out or stopping use leaves your account and saved records in place. To delete your account, submit a request for administrator approval. You can confirm deletion as soon as the request is approved. You have 24 hours from approval to confirm with your Penny password, unless approval is withdrawn sooner. If your account does not have a password, you must establish one before confirming account deletion.

        If you own an organization workspace, you must transfer ownership to an eligible member before deleting your account. Deletion may also be blocked if removing your personal workspace would affect other users’ records.

        When deletion succeeds, Penny removes your account and personal workspace data. Shared financial records remain so the organization keeps its financial history. Penny removes your attribution as creator or contributor from those records. Identifying information in retained notifications associated with your actions is removed where possible. Free text in shared records or older messages may still identify you. Copies you or others already downloaded remain where they were saved.

        Financial advice

        Penny helps you track and review your finances. It does not move money, verify bank balances or provide financial advice.

        Policy updates

        We may update this policy when Penny changes how it handles information. The current policy is available in Penny.
        """, "text/plain; charset=utf-8");

    [HttpGet("terms")]
    public ContentResult Terms() => Content("""
        Terms of Service

        These terms explain the rules that apply when you use Penny to track and review financial information.

        Acceptance of terms

        By using Penny, you agree to these terms.

        Accounts and security

        Keep your account information accurate and your sign-in details private. Use only accounts and workspaces you have permission to access. Keep any reports you download in a place where only authorized people can access them.

        Permitted use

        You may use Penny to track and review finances in your personal workspace or in organization workspaces you are authorized to use. Do not try to access another person’s account or records without permission, interfere with the service, or use Penny for unlawful activity.

        Financial information disclaimer

        Penny’s balances and reports are based on the information you enter. Check your records and calculations before relying on them. Penny does not move money, verify bank balances, or provide financial, tax, legal or investment advice.

        Your content

        You are responsible for the information you enter. In shared workspaces, enter and share only information you have permission to use. Other members may see your entries according to their workspace permissions. Shared financial records may remain after you leave a workspace or delete your account, as explained in the Privacy Policy.

        Availability and changes

        Penny may be temporarily unavailable during maintenance or outages. Features and these terms may change over time. The current terms are available in Penny.

        Limitation of liability

        To the extent permitted by law, you are responsible for financial decisions you make using Penny. Penny does not guarantee uninterrupted access or error-free reports. These terms do not limit any rights or remedies that cannot lawfully be limited.

        Termination

        You may stop using Penny at any time. To close your account, follow the deletion process in the Privacy Policy. Your account access ends when deletion is complete. Keep any records you need before confirming deletion.
        """, "text/plain; charset=utf-8");
}
