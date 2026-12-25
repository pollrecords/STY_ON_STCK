// Story in Stock on iPhone: puts the keepsake card in Photos and opens the iPhone's share list (LINE is in it).
// Used by Gallery.cs.
#import <UIKit/UIKit.h>
#import "UnityInterface.h"

extern "C" void StorySaveToPhotos(const char* path)
{
    if (path == NULL) return;
    UIImage* picture = [UIImage imageWithContentsOfFile:[NSString stringWithUTF8String:path]];
    if (picture != nil) UIImageWriteToSavedPhotosAlbum(picture, nil, NULL, NULL);
}

extern "C" void StorySharePicture(const char* path, const char* text)
{
    if (path == NULL) return;
    UIImage* picture = [UIImage imageWithContentsOfFile:[NSString stringWithUTF8String:path]];
    if (picture == nil) return;
    NSMutableArray* items = [NSMutableArray arrayWithObject:picture];
    if (text != NULL && text[0] != 0) [items addObject:[NSString stringWithUTF8String:text]];

    UIViewController* game = UnityGetGLViewController();
    UIActivityViewController* list = [[UIActivityViewController alloc] initWithActivityItems:items applicationActivities:nil];
    if (list.popoverPresentationController != nil)   // iPad: the list needs a place to come out of
    {
        list.popoverPresentationController.sourceView = game.view;
        list.popoverPresentationController.sourceRect = CGRectMake(CGRectGetMidX(game.view.bounds), CGRectGetMaxY(game.view.bounds) - 1, 1, 1);
    }
    [game presentViewController:list animated:YES completion:nil];
}
