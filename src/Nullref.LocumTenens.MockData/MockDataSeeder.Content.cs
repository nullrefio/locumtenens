namespace Nullref.LocumTenens.MockData;

/// <summary>
/// The prose banks the seeder draws from. Split out of <c>MockDataSeeder.cs</c> so the seeding
/// logic stays readable — these are data, not behavior.
/// </summary>
/// <remarks>
/// The copy is written to sound like a real locums board rather than lorem ipsum, because a demo
/// is judged on whether the words on a job card look like words someone wrote. It is all invented:
/// no real facility, recruiter or clinician is named anywhere in this file.
/// </remarks>
public static partial class MockDataSeeder
{
    private static readonly string[] _settings =
    [
        "Acute Care Hospital",
        "Community Hospital",
        "University Teaching Hospital",
        "Level I Trauma Center",
        "Level II Trauma Center",
        "Critical Access Hospital",
        "Ambulatory Surgery Center",
        "Multi-Specialty Medical Group",
        "Federally Qualified Health Center",
        "Behavioral Health Hospital",
        "Rural Health Clinic",
        "Non-Profit Health System",
        "Regional Health System",
        "Outpatient Specialty Clinic",
        "Veterans Health Facility",
        "Children's Hospital",
    ];

    private static readonly string[] _facilityTypes =
    [
        "Medical Center",
        "Memorial Hospital",
        "Regional Health",
        "General Hospital",
        "Community Hospital",
        "Health Partners",
        "Health System",
        "Specialty Institute",
        "Medical Group",
        "Regional Medical Center",
        "Health Network",
        "Care Alliance",
    ];

    private static readonly string[] _facilityPrefixes =
    [
        "St. Anne's", "Mercy Ridge", "Baptist Grove", "Cedar Valley", "Ridgeview", "Northgate",
        "Oak Hollow", "Summit Peak", "Blue Ridge", "Harborview", "Stonebridge", "Fair Haven",
        "Silver Creek", "Willow Park", "Granite Falls", "Lakeshore",
    ];

    private static readonly string[] _facilityJobTitles =
    [
        "Director of Provider Recruitment",
        "Physician Recruiter",
        "Medical Staff Coordinator",
        "Provider Services Manager",
        "Chief Medical Officer",
        "VP, Medical Affairs",
        "Locums Program Manager",
        "Talent Acquisition Partner",
        "Credentialing Specialist",
    ];

    private static readonly string[] _shifts =
    [
        "Monday–Friday, 7:00am–3:30pm",
        "Monday–Friday, 8:00am–5:00pm",
        "24-hour call coverage",
        "7 on / 7 off",
        "Day shifts, 10-hour blocks",
        "Night shifts, 7:00pm–7:00am",
        "Rotating days and nights",
        "Clinic hours, Monday–Friday",
        "Flexible scheduling available",
        "Weekend coverage, Friday–Monday",
        "12-hour shifts, 3 days per week",
        "Block scheduling, 2 weeks on / 2 weeks off",
        "Swing shift, 3:00pm–11:00pm",
    ];

    private static readonly string[] _calls =
    [
        "No call",
        "1:4 call rotation",
        "Weekend call only",
        "24/7 in-house call",
        "1:6 call rotation",
        "Night call 1:3",
        "No weekends, no holiday call",
        "Beeper call from home",
        "Shared call with three-provider group",
    ];

    private static readonly string[] _hoursPerWeek =
    [
        "36–40", "40", "32–36", "24–36", "40+", "Part-time available", "Flexible", "20–30",
    ];

    private static readonly string[] _requirementBank =
    [
        "Board certified or board eligible",
        "Active state license, or IMLC eligibility",
        "Current DEA registration",
        "Active BLS and ACLS certification",
        "Minimum two years of post-training experience",
        "Clean background and malpractice history",
        "EMR proficiency (Epic or Cerner preferred)",
        "Procedural experience required",
        "Comfortable supervising advanced practice providers",
        "Available for the full length of the assignment",
        "New graduates considered with strong references",
        "Privileging completed prior to start date",
        "PALS certification required",
        "Willing to cover weekend rotations",
        "Fluent English with strong documentation habits",
        "Prior locum tenens experience preferred",
    ];

    private static readonly string[] _highlightBank =
    [
        "Travel and lodging arranged and paid",
        "Malpractice with tail coverage included",
        "Licensing support, including IMLC processing",
        "Credentialing handled end to end",
        "No prior authorization or billing duties",
        "Dedicated scribe support on clinic days",
        "Experienced nursing team, low turnover",
        "Epic on site, training provided",
        "Rental car and airfare covered",
        "Weekly direct deposit",
        "Extension likely for the right provider",
        "Local candidates welcome — commuting stipend available",
        "Independent contractor (1099)",
        "Set your own schedule",
    ];

    private static readonly string[] _titleSuffixes =
    [
        "start ASAP",
        "immediate coverage needed",
        "ongoing, extensions likely",
        "block scheduling available",
        "no call",
        "IMLC accepted",
        "outpatient only",
        "high-volume practice",
        "eight, ten and twelve hour shifts",
        "weekend coverage",
        "quick credentialing",
        "dedicated support team",
        "flexible start date",
        "six-month coverage",
        "full-time or part-time",
    ];

    private static readonly string[] _headlineTemplates =
    [
        "Board-certified {0} with {1} years in practice",
        "{0} · {1} years across locum and permanent coverage",
        "Experienced {0} clinician seeking flexible assignments",
        "{0} specialist · {1} years, licensed in multiple states",
        "{0} provider available for nationwide locum coverage",
        "{0} · {1} years, comfortable in high-acuity settings",
    ];

    private static readonly string[] _resumeTemplates =
    [
        "{1} years of {0} practice across community hospitals and academic centers. High-volume comfortable, strong EMR fluency in Epic and Cerner, and an unblemished malpractice history.",
        "Fellowship-trained in {0} with {1} years of experience. Regularly takes call, mentors residents, and has led two service-line quality initiatives.",
        "{0} provider with {1} years split between rural critical-access and tertiary settings. Licensed in several states and credentialed quickly through the IMLC.",
        "Broad {0} background over {1} years, including locum assignments from four to twenty-six weeks. Available at short notice and comfortable with weekend coverage.",
        "{1} years in {0}, most recently in a group of six covering a 250-bed facility. Looking for assignments with a predictable schedule and a defined scope.",
    ];

    private static readonly string[] _coverLetterTemplates =
    [
        "I came across the {0} opening in {1} and it lines up closely with what I am looking for next. I have covered similar services for several years and can start on short notice. Happy to send references and my full CV.",
        "Please consider me for the {0} role in {1}. My background matches the scope described, I hold an active license in the state, and my credentialing paperwork is current. I would welcome a call this week.",
        "I am very interested in the {0} position in {1}. I have handled comparable case volume and call structure, and the schedule fits my availability well. Let me know what documentation would be most useful.",
        "Writing to express interest in the {0} opening in {1}. I have worked both hospital-based and clinic settings, adapt quickly to new EMRs, and am comfortable with the call expectations described.",
        "The {0} opportunity in {1} caught my eye. I have been covering this specialty for a number of years and am specifically looking for an assignment of this length. I am flexible on the start date.",
        "I would like to be considered for the {0} assignment in {1}. I am licensed in the state already, which should shorten the credentialing timeline considerably. Available to talk any afternoon this week.",
    ];

    private static readonly string[] _recruiterReplyTemplates =
    [
        "Thanks for reaching out — your background looks like a strong fit. Do you have availability for a fifteen-minute call this week to walk through the schedule?",
        "Appreciate the note. I have passed your CV to the medical director. Could you confirm which states you are currently licensed in?",
        "Good to hear from you. The assignment is still open and we are hoping to have someone credentialed within six weeks. Would that timeline work on your end?",
        "Thanks for applying. One question before we go further — are you able to cover the weekend rotation described in the posting, or would you need that adjusted?",
        "We would like to move forward with a phone screen. I have a few slots open Thursday and Friday afternoon; let me know what suits.",
        "Thank you for your interest. The client has asked for two professional references — would you be able to send those across?",
    ];

    private static readonly string[] _facilityNoteTemplates =
    [
        "Strong CV — checking license status.",
        "Good fit on paper. Scheduling a screen.",
        "Asked for two references.",
        "Wants a longer assignment than we posted.",
        "Great phone screen. Moving forward.",
        "Needs licensure — would add six weeks.",
        "Second choice if the first candidate falls through.",
        "Available later than we need. Keeping on file.",
    ];

    private static readonly string[] _firstNames =
    [
        "James", "Mary", "Robert", "Patricia", "John", "Jennifer", "Michael", "Linda", "David", "Elizabeth",
        "William", "Barbara", "Richard", "Susan", "Joseph", "Jessica", "Thomas", "Sarah", "Christopher", "Karen",
        "Charles", "Nancy", "Daniel", "Lisa", "Matthew", "Betty", "Anthony", "Margaret", "Mark", "Sandra",
        "Donald", "Ashley", "Steven", "Kimberly", "Andrew", "Emily", "Paul", "Donna", "Joshua", "Michelle",
        "Kenneth", "Dorothy", "Kevin", "Carol", "Brian", "Amanda", "George", "Melissa", "Edward", "Deborah",
        "Amara", "Priya", "Wei", "Diego", "Fatima", "Nikolai", "Chidi", "Yuki", "Rosa", "Omar",
    ];

    private static readonly string[] _lastNames =
    [
        "Smith", "Johnson", "Williams", "Brown", "Jones", "Garcia", "Miller", "Davis", "Rodriguez", "Martinez",
        "Hernandez", "Lopez", "Gonzalez", "Wilson", "Anderson", "Thomas", "Taylor", "Moore", "Jackson", "Martin",
        "Lee", "Perez", "Thompson", "White", "Harris", "Sanchez", "Clark", "Ramirez", "Lewis", "Robinson",
        "Walker", "Young", "Allen", "King", "Wright", "Scott", "Torres", "Nguyen", "Hill", "Flores",
        "Green", "Adams", "Nelson", "Baker", "Hall", "Rivera", "Campbell", "Mitchell", "Carter", "Roberts",
        "Okafor", "Patel", "Chen", "Kowalski", "Haddad", "Petrov", "Osei", "Tanaka", "Silva", "Ahmed",
    ];

    /// <summary>
    /// One <see cref="NewsArticle"/>'s content. Every article is fictional, written for this mock
    /// site, and names only the made-up people on the leadership page.
    /// </summary>
    private readonly record struct NewsArticleSeed(
        string Slug,
        string Title,
        string Summary,
        string[] Text,
        DateTime PostDate,
        string? SourceUrl);

    /// <summary>
    /// 11 fictional articles, newest first.
    /// </summary>
    private static readonly NewsArticleSeed[] _newsArticles =
    [
        new NewsArticleSeed(
            Slug: "locumtenens-wins-clinician-choice-award",
            Title: "LocumTenens Wins Clinician Choice Award",
            Summary: "Clinicians rated their assignment experience in the annual survey.",
            Text: [
            "LocumTenens has received the Clinician Choice Award for the second time, based on ratings from clinicians who completed an assignment in the past year.",
            "\"The scores that matter to us are about pay being what the posting said and schedules holding,\" said Marcus Ellery, president.",
            "Respondents pointed to published pay, direct messaging with facilities and faster licensing support.",
            "This article is fictional sample content for a demonstration site.",
        ],
            PostDate: new DateTime(2026, 2, 16, 0, 0, 0, DateTimeKind.Utc),
            SourceUrl: null),
        new NewsArticleSeed(
            Slug: "community-care-grant-first-recipient",
            Title: "First Community Care Grant Goes to a Rural Mobile Clinic",
            Summary: "A mobile clinic serving three counties is the first recipient.",
            Text: [
            "LocumTenens has named a three-county mobile clinic as the first recipient of its Community Care Grant.",
            "The clinic offers primary and behavioral health visits in towns with no full-time provider.",
            "Applications for next year's grant open in the fall to nonprofit and hospital-based programs.",
            "This article is fictional sample content for a demonstration site.",
        ],
            PostDate: new DateTime(2026, 2, 10, 0, 0, 0, DateTimeKind.Utc),
            SourceUrl: null),
        new NewsArticleSeed(
            Slug: "in-house-recruiters-survey",
            Title: "In-House Recruiters Say They Need More Support From Leadership",
            Summary: "A survey of facility recruiting teams looks at what helps them hire.",
            Text: [
            "A survey of in-house physician and advanced practice recruiters found most feel strongly about their work and stretched thin.",
            "Respondents asked for leadership support, clearer compensation approval and earlier notice of departures.",
            "Facilities that planned coverage a quarter ahead reported filling roles sooner.",
            "This article is fictional sample content for a demonstration site.",
        ],
            PostDate: new DateTime(2025, 9, 19, 0, 0, 0, DateTimeKind.Utc),
            SourceUrl: null),
        new NewsArticleSeed(
            Slug: "maternal-mental-health-training",
            Title: "New Maternal Mental Health Courses Open to Locum Clinicians",
            Summary: "A three-part continuing education series is now available.",
            Text: [
            "LocumTenens has opened a three-part continuing education series on maternal mental health to clinicians on assignment.",
            "The courses cover screening, referral and reducing stigma, with a focus on counties without birthing hospitals.",
            "\"Many of our clinicians are the only specialist in town that week,\" said Lauren Mbeki, chief medical officer.",
            "This article is fictional sample content for a demonstration site.",
        ],
            PostDate: new DateTime(2025, 7, 8, 0, 0, 0, DateTimeKind.Utc),
            SourceUrl: null),
        new NewsArticleSeed(
            Slug: "why-satisfied-clinicians-still-move",
            Title: "Why Satisfied Clinicians Still Change Jobs",
            Summary: "Flexibility and schedule control weigh as much as pay.",
            Text: [
            "A survey of physicians and advanced practice providers found many who like their current role still expect to move within two years.",
            "Pay matters, but control over schedule and time away ranked close behind.",
            "For a growing group, locum work is a deliberate choice rather than a stopgap.",
            "This article is fictional sample content for a demonstration site.",
        ],
            PostDate: new DateTime(2025, 5, 6, 0, 0, 0, DateTimeKind.Utc),
            SourceUrl: null),
        new NewsArticleSeed(
            Slug: "purpose-in-medicine-study",
            Title: "Study Looks at Purpose in Medicine",
            Summary: "Clinicians who see their work as a calling report handling change better.",
            Text: [
            "A LocumTenens study asked clinicians what drew them to medicine and whether that reason still holds.",
            "Those who described the work as a calling reported higher satisfaction and were more likely to recommend it.",
            "Time with patients and fewer administrative tasks were the most common things that restored it.",
            "This article is fictional sample content for a demonstration site.",
        ],
            PostDate: new DateTime(2025, 3, 5, 0, 0, 0, DateTimeKind.Utc),
            SourceUrl: null),
        new NewsArticleSeed(
            Slug: "locumtenens-marks-anniversary",
            Title: "LocumTenens Marks Another Year of Connecting Clinicians and Facilities",
            Summary: "A look back at what changed on the job board.",
            Text: [
            "LocumTenens is marking its anniversary with a review of the past year.",
            "Every posting now shows pay, dates, schedule and facility before a clinician applies.",
            "\"We want the first conversation to be about the work, not about what it pays,\" said Marcus Ellery, president.",
            "This article is fictional sample content for a demonstration site.",
        ],
            PostDate: new DateTime(2025, 2, 5, 0, 0, 0, DateTimeKind.Utc),
            SourceUrl: null),
        new NewsArticleSeed(
            Slug: "rural-and-urban-staffing-challenges",
            Title: "Rural and Urban Practices Face Different Staffing Challenges",
            Summary: "Recruitment tops the list outside cities.",
            Text: [
            "A survey of medical practices compared staffing challenges across rural, suburban and urban settings.",
            "Rural leaders named physician and advanced practice recruitment as their biggest problem far more often than urban leaders did.",
            "Telehealth adoption was associated with shorter waits in all three settings.",
            "This article is fictional sample content for a demonstration site.",
        ],
            PostDate: new DateTime(2024, 10, 1, 0, 0, 0, DateTimeKind.Utc),
            SourceUrl: null),
        new NewsArticleSeed(
            Slug: "locumtenens-named-top-workplace",
            Title: "LocumTenens Named a Top Regional Workplace",
            Summary: "Associates rated culture and growth opportunities.",
            Text: [
            "LocumTenens has been listed among the region's top workplaces based on an anonymous associate survey.",
            "Associates cited the mentoring program and clear paths to promotion.",
            "This article is fictional sample content for a demonstration site.",
        ],
            PostDate: new DateTime(2024, 9, 4, 0, 0, 0, DateTimeKind.Utc),
            SourceUrl: null),
        new NewsArticleSeed(
            Slug: "onboarding-and-job-satisfaction",
            Title: "Good Onboarding Goes With Higher Job Satisfaction",
            Summary: "Structured onboarding helps permanent and locum hires alike.",
            Text: [
            "New research links a structured onboarding process with higher satisfaction among physicians and advanced practice providers.",
            "Locum hires valued a named contact and system access on day one; permanent hires wanted relocation and community information.",
            "Fewer than two thirds of respondents said they had received formal onboarding at their current job.",
            "This article is fictional sample content for a demonstration site.",
        ],
            PostDate: new DateTime(2024, 7, 15, 0, 0, 0, DateTimeKind.Utc),
            SourceUrl: null),
        new NewsArticleSeed(
            Slug: "faster-credentialing-partnership",
            Title: "Partnership Aims to Shorten Credentialing Time",
            Summary: "Automated verification cuts the wait before a first shift.",
            Text: [
            "LocumTenens is piloting automated credential verification to shorten the time between an accepted offer and a first shift.",
            "Clinicians keep one set of documents and share it with each facility they work with.",
            "\"Paperwork should not be the reason a unit is short,\" said Graham Oduya, executive vice president of technology.",
            "This article is fictional sample content for a demonstration site.",
        ],
            PostDate: new DateTime(2024, 4, 16, 0, 0, 0, DateTimeKind.Utc),
            SourceUrl: null),
    ];
}
