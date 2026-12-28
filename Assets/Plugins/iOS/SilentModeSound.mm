#import <AVFoundation/AVFoundation.h>

// 음악 앱처럼 무음 모드에서도 들리게 한다. 듣고 있던 다른 앱의 음악은 끄지 않는다.
extern "C" void PlaySoundInSilentMode()
{
    AVAudioSession* session = [AVAudioSession sharedInstance];
    NSError* error = nil;
    if (![session setCategory: AVAudioSessionCategoryPlayback withOptions: AVAudioSessionCategoryOptionMixWithOthers error: &error]
        || ![session setActive: YES error: &error])
        NSLog(@"무음 모드 소리 설정 실패: %@", error);
}
