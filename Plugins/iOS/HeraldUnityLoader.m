#import <Foundation/Foundation.h>
#import <UIKit/UIKit.h>

// Defined in HeraldUnityBridge.swift.
extern void HeraldUnity_installNotificationDelegate(void);
extern void HeraldUnity_setPushToken(const void *bytes, int length);

// Unity's app controller owns the app delegate, so the bridge hooks in from here: it installs the notification
// center delegate as the app finishes launching (before iOS delivers a tap that launched the app) and forwards the
// APNs token Unity broadcasts. Unity passes the token NSData as the notification's userInfo, which Swift can't read.
@interface HeraldUnityLoader : NSObject
@end

@implementation HeraldUnityLoader

+ (void)load {
    NSNotificationCenter *center = [NSNotificationCenter defaultCenter];
    [center addObserverForName:UIApplicationDidFinishLaunchingNotification object:nil queue:nil usingBlock:^(NSNotification *note) {
        HeraldUnity_installNotificationDelegate();
    }];
    [center addObserverForName:@"kUnityDidRegisterForRemoteNotificationsWithDeviceToken" object:nil queue:nil usingBlock:^(NSNotification *note) {
        id token = [note.userInfo isKindOfClass:[NSData class]] ? (id)note.userInfo : note.object;
        if ([token isKindOfClass:[NSData class]]) {
            HeraldUnity_setPushToken([token bytes], (int)[token length]);
        }
    }];
}

@end
