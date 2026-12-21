// Entry point for the macOS standalone player, linked against the Unity
// framework bundled by the current build. Unity still owns the entire run loop.
#import <Foundation/Foundation.h>

int PlayerMain(int argc, const char *argv[]);

int main(int argc, const char *argv[])
{
    @autoreleasepool {
        // Register before AppKit creates its timers. Registration is process-local
        // and leaves explicit command-line and user preferences in control.
        [[NSUserDefaults standardUserDefaults] registerDefaults:@{@"NSAppSleepDisabled": @YES}];
    }
    return PlayerMain(argc, argv);
}
