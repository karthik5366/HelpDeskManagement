using HelpDesk.Api.Models;
using HelpDesk.Contracts;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Api.Data;

public static class DemoDataSeeder
{
    public static async Task<int> SeedIfEmptyAsync(
        HelpDeskContext context,
        CancellationToken cancellationToken = default)
    {
        if (await context.Tickets.AnyAsync(cancellationToken))
        {
            return 0;
        }

        var now = DateTime.UtcNow;

        var tickets = new List<Ticket>
        {
            CreateSeedTicket(
                "VPN disconnects every 15 minutes on Wi-Fi",
                "Remote staff on Windows 11 report dropped VPN sessions after idle handoffs.",
                TicketConstants.PriorityHigh,
                TicketConstants.StatusOpen,
                "Ananya Sharma",
                now.AddDays(-1),
                [
                    (TicketEventTypes.Comment, "Collected client WireGuard logs; investigating MTU mismatch.", "Network Team", now.AddHours(-18))
                ]),
            CreateSeedTicket(
                "Payroll export fails with HTTP 500",
                "Monthly payroll CSV export throws a timeout for departments with >500 employees.",
                TicketConstants.PriorityHigh,
                TicketConstants.StatusInProgress,
                "Rohan Verma",
                now.AddDays(-2),
                [
                    (TicketEventTypes.StatusChanged, "Status changed from 'Open' to 'In Progress'.", "Backend Team", now.AddDays(-1).AddHours(-12)),
                    (TicketEventTypes.Comment, "Reproduced on staging; streaming response patch in review.", "Karthik Polisetti", now.AddHours(-20))
                ]),
            CreateSeedTicket(
                "Unable to access conference room projector",
                "HDMI input on Room 3B displays 'No Signal' from USB-C docks.",
                TicketConstants.PriorityMedium,
                TicketConstants.StatusOpen,
                "Priya Nair",
                now.AddDays(-2).AddHours(-6)),
            CreateSeedTicket(
                "Password reset email delayed by 20 minutes",
                "Users clicking Forgot Password receive tokens long after they expire.",
                TicketConstants.PriorityHigh,
                TicketConstants.StatusInProgress,
                "Vikram Patel",
                now.AddDays(-3),
                [
                    (TicketEventTypes.StatusChanged, "Status changed from 'Open' to 'In Progress'.", "Identity Ops", now.AddDays(-2).AddHours(-14))
                ]),
            CreateSeedTicket(
                "Install Docker Desktop on onboarding laptop",
                "New backend engineer needs local container runtime approved and installed.",
                TicketConstants.PriorityLow,
                TicketConstants.StatusClosed,
                "Sneha Reddy",
                now.AddDays(-5),
                [
                    (TicketEventTypes.StatusChanged, "Status changed from 'Open' to 'In Progress'.", "IT Asset Team", now.AddDays(-4).AddHours(-8)),
                    (TicketEventTypes.StatusChanged, "Status changed from 'In Progress' to 'Closed'.", "IT Asset Team", now.AddDays(-4))
                ]),
            CreateSeedTicket(
                "Shared mailbox permissions missing for Finance",
                "Two new analysts cannot see invoices@company.example in Outlook.",
                TicketConstants.PriorityMedium,
                TicketConstants.StatusOpen,
                "Arjun Mehta",
                now.AddDays(-4)),
            CreateSeedTicket(
                "Thermal printer skipping receipt labels",
                "Front-desk Zebra printer skips every second label after firmware update.",
                TicketConstants.PriorityMedium,
                TicketConstants.StatusInProgress,
                "Deepa Iyer",
                now.AddDays(-6),
                [
                    (TicketEventTypes.StatusChanged, "Status changed from 'Open' to 'In Progress'.", "Hardware Support", now.AddDays(-5).AddHours(-10)),
                    (TicketEventTypes.Comment, "Calibration test completed; waiting on replacement media roll.", "Hardware Support", now.AddDays(-4).AddHours(-5))
                ]),
            CreateSeedTicket(
                "Request second monitor for QA workstation",
                "Manual regression testing benefits from side-by-side browser view.",
                TicketConstants.PriorityLow,
                TicketConstants.StatusOpen,
                "Kiran Rao",
                now.AddDays(-7)),
            CreateSeedTicket(
                "GitLab SSO certificate renewal reminder",
                "SAML signing certificate expires in 14 days and needs rotation.",
                TicketConstants.PriorityHigh,
                TicketConstants.StatusClosed,
                "Karthik Polisetti",
                now.AddDays(-9),
                [
                    (TicketEventTypes.StatusChanged, "Status changed from 'Open' to 'In Progress'.", "Security Team", now.AddDays(-8)),
                    (TicketEventTypes.Comment, "Uploaded new certificate and verified login flow.", "Security Team", now.AddDays(-7).AddHours(-6)),
                    (TicketEventTypes.StatusChanged, "Status changed from 'In Progress' to 'Closed'.", "Security Team", now.AddDays(-7))
                ]),
            CreateSeedTicket(
                "Slack notifications muted on macOS Sequoia",
                "Desktop banner alerts stop appearing after OS upgrade despite enabled prefs.",
                TicketConstants.PriorityLow,
                TicketConstants.StatusClosed,
                "Meera Joshi",
                now.AddDays(-11),
                [
                    (TicketEventTypes.StatusChanged, "Status changed from 'Open' to 'Closed'.", "Desktop Support", now.AddDays(-10))
                ]),
            CreateSeedTicket(
                "Database staging backup restore drill",
                "Quarterly verification of point-in-time recovery metrics and runbook timing.",
                TicketConstants.PriorityMedium,
                TicketConstants.StatusClosed,
                "Rahul Kulkarni",
                now.AddDays(-14),
                [
                    (TicketEventTypes.StatusChanged, "Status changed from 'Open' to 'In Progress'.", "DBA Team", now.AddDays(-13)),
                    (TicketEventTypes.Comment, "Restore completed in 6m 42s with zero data loss.", "DBA Team", now.AddDays(-12)),
                    (TicketEventTypes.StatusChanged, "Status changed from 'In Progress' to 'Closed'.", "DBA Team", now.AddDays(-12))
                ]),
            CreateSeedTicket(
                "Keyboard spacebar sticking on loaner ThinkPad",
                "Asset #LP-2041 returned with mechanical bounce on the space key.",
                TicketConstants.PriorityLow,
                TicketConstants.StatusInProgress,
                "Nikhil Gupta",
                now.AddDays(-1),
                [
                    (TicketEventTypes.StatusChanged, "Status changed from 'Open' to 'In Progress'.", "Hardware Support", now.AddHours(-10))
                ])
        };

        context.Tickets.AddRange(tickets);
        await context.SaveChangesAsync(cancellationToken);
        return tickets.Count;
    }

    private static Ticket CreateSeedTicket(
        string title,
        string description,
        string priority,
        string status,
        string raisedBy,
        DateTime createdAtUtc,
        IEnumerable<(string EventType, string Message, string Actor, DateTime AtUtc)>? extraEvents = null)
    {
        var ticket = new Ticket
        {
            Title = title,
            Description = description,
            Priority = priority,
            Status = status,
            RaisedBy = raisedBy,
            CreatedDate = createdAtUtc
        };

        ticket.Events.Add(new TicketEvent
        {
            EventType = TicketEventTypes.Created,
            Message = $"Ticket created with priority '{priority}' and status '{TicketConstants.StatusOpen}'.",
            Actor = raisedBy,
            CreatedAtUtc = createdAtUtc
        });

        if (extraEvents is not null)
        {
            foreach (var (eventType, message, actor, atUtc) in extraEvents)
            {
                ticket.Events.Add(new TicketEvent
                {
                    EventType = eventType,
                    Message = message,
                    Actor = actor,
                    CreatedAtUtc = atUtc
                });
            }
        }

        return ticket;
    }
}
