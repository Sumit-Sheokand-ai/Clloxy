using Foundation;
using UIKit;
using UserNotifications;

namespace Clloxy
{
    [Register("AppDelegate")]
    public class AppDelegate : MauiUIApplicationDelegate, IUNUserNotificationCenterDelegate
    {
        protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();

        public override bool FinishedLaunching(UIApplication application, NSDictionary launchOptions)
        {
            var result = base.FinishedLaunching(application, launchOptions);

            // Subscribe to screenshot notification — iOS cannot BLOCK screenshots,
            // only detect them and warn the user.
            NSNotificationCenter.DefaultCenter.AddObserver(
                UIApplication.UserDidTakeScreenshotNotification,
                OnScreenshotTaken);

            // Register for remote notifications (APNs) using modern UNUserNotificationCenter
            UNUserNotificationCenter.Current.Delegate = this;
            UNUserNotificationCenter.Current.RequestAuthorization(
                UNAuthorizationOptions.Alert | UNAuthorizationOptions.Sound | UNAuthorizationOptions.Badge,
                (granted, error) =>
                {
                    if (granted)
                        MainThread.BeginInvokeOnMainThread(() =>
                            UIApplication.SharedApplication.RegisterForRemoteNotifications());
                });

            return result;
        }

        // Called by the Objective-C runtime when APNs issues a device token.
        // [Export] required because MauiUIApplicationDelegate no longer exposes these as virtual overrides.
        [Export("application:didRegisterForRemoteNotificationsWithDeviceToken:")]
        public void RegisteredForRemoteNotifications(UIApplication application, NSData deviceToken)
        {
            var tokenBytes = deviceToken.ToArray();
            var pushToken = BitConverter.ToString(tokenBytes).Replace("-", "").ToLowerInvariant();

            // In production: call DeviceRegistrationService.UpdatePushTokenAsync(pushToken, "APNS")
            System.Diagnostics.Debug.WriteLine($"[APNs] Device token: {pushToken}");
        }

        // Called when APNs registration fails
        [Export("application:didFailToRegisterForRemoteNotificationsWithError:")]
        public void FailedToRegisterForRemoteNotifications(UIApplication application, NSError error)
        {
            System.Diagnostics.Debug.WriteLine($"[APNs] Registration failed: {error.LocalizedDescription}");
        }

        // Called for silent push notifications (content-available: 1)
        // Payload is always { type: "new_message" } — zero plaintext
        [Export("application:didReceiveRemoteNotification:fetchCompletionHandler:")]
        public void DidReceiveRemoteNotification(UIApplication application, NSDictionary userInfo,
            Action<UIBackgroundFetchResult> completionHandler)
        {
            System.Diagnostics.Debug.WriteLine("[APNs] Silent push received — fetching pending messages");
            // In production: trigger MessagingService.FetchPendingMessagesAsync()
            completionHandler(UIBackgroundFetchResult.NewData);
        }

        private void OnScreenshotTaken(NSNotification notification)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                System.Diagnostics.Debug.WriteLine("[Security] Screenshot detected on iOS");
                // Optionally display an in-app warning banner
            });
        }
    }
}
