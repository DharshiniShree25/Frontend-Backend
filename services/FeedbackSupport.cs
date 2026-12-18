namespace SCADNav.Managers
{
    /// <summary>Central support address used for feedback emails and owner-only feedback access.</summary>
    public static class FeedbackSupport
    {
        // Create this mailbox for the app owner. Keep it in sync with firestore.rules.
        public const string Email = "scadnav.feedback@gmail.com";
    }
}
