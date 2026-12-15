// Nearby, encrypted phone-to-phone messages for a shared table (Apple's Multipeer Connectivity; no internet).
#import <Foundation/Foundation.h>
#import <UIKit/UIKit.h>
#import <MultipeerConnectivity/MultipeerConnectivity.h>

static NSString *const kService = @"archemlab";
@class LabPeer;
// What the connection is doing, for the screen and the device log.
static void Note(LabPeer *peer, NSString *text);
static const NSUInteger kMaximumInbox = 4000;

@interface LabPeer : NSObject <MCSessionDelegate, MCNearbyServiceAdvertiserDelegate, MCNearbyServiceBrowserDelegate>
@property (nonatomic, strong) MCPeerID *me;
@property (nonatomic, strong) MCSession *session;
@property (nonatomic, strong) MCNearbyServiceAdvertiser *advertiser;
@property (nonatomic, strong) MCNearbyServiceBrowser *browser;
@property (nonatomic, strong) NSMutableArray<MCPeerID *> *rooms;
@property (nonatomic, strong) NSMutableArray<NSArray *> *inbox;
@property (nonatomic, assign) BOOL failed;
@property (nonatomic, copy) NSString *status;
@end

@implementation LabPeer
- (instancetype)initWithName:(NSString *)name host:(BOOL)host {
    self = [super init];
    _rooms = [NSMutableArray array];
    _inbox = [NSMutableArray array];
    _me = [[MCPeerID alloc] initWithDisplayName:name];
    _session = [[MCSession alloc] initWithPeer:_me securityIdentity:nil encryptionPreference:MCEncryptionRequired];
    _session.delegate = self;
    if (host) {
        _advertiser = [[MCNearbyServiceAdvertiser alloc] initWithPeer:_me discoveryInfo:@{@"v": @"1"} serviceType:kService];
        _advertiser.delegate = self;
        [_advertiser startAdvertisingPeer];
        Note(self, [NSString stringWithFormat:@"advertising as %@", name]);
    } else {
        _browser = [[MCNearbyServiceBrowser alloc] initWithPeer:_me serviceType:kService];
        _browser.delegate = self;
        [_browser startBrowsingForPeers];
        Note(self, @"browsing");
    }
    return self;
}
- (void)stop {
    [_advertiser stopAdvertisingPeer];
    [_browser stopBrowsingForPeers];
    _advertiser.delegate = nil; _browser.delegate = nil; _session.delegate = nil;
    [_session disconnect];
}
- (void)advertiser:(MCNearbyServiceAdvertiser *)a didReceiveInvitationFromPeer:(MCPeerID *)p withContext:(NSData *)c invitationHandler:(void (^)(BOOL, MCSession *))handler {
    Note(self, [NSString stringWithFormat:@"invited by %@", p.displayName]);
    handler(_session.connectedPeers.count < kMCSessionMaximumNumberOfPeers - 1, _session);
}
- (void)advertiser:(MCNearbyServiceAdvertiser *)a didNotStartAdvertisingPeer:(NSError *)e { _failed = YES; Note(self, [NSString stringWithFormat:@"advertise failed: %@ (%ld)", e.localizedDescription, (long)e.code]); }
- (void)browser:(MCNearbyServiceBrowser *)b foundPeer:(MCPeerID *)p withDiscoveryInfo:(NSDictionary *)i {
    Note(self, [NSString stringWithFormat:@"found %@ info %@", p.displayName, i]);
    if (![i[@"v"] isEqual:@"1"]) return;
    @synchronized (_rooms) { if (![_rooms containsObject:p]) [_rooms addObject:p]; }
}
- (void)browser:(MCNearbyServiceBrowser *)b lostPeer:(MCPeerID *)p { @synchronized (_rooms) { [_rooms removeObject:p]; } }
- (void)browser:(MCNearbyServiceBrowser *)b didNotStartBrowsingForPeers:(NSError *)e { _failed = YES; Note(self, [NSString stringWithFormat:@"browse failed: %@ (%ld)", e.localizedDescription, (long)e.code]); }
- (void)session:(MCSession *)s peer:(MCPeerID *)p didChangeState:(MCSessionState)state {
    Note(self, [NSString stringWithFormat:@"%@ %@", p.displayName, state == MCSessionStateConnected ? @"connected" : state == MCSessionStateConnecting ? @"connecting" : @"not connected"]);
}
- (void)session:(MCSession *)s didReceiveData:(NSData *)d fromPeer:(MCPeerID *)p {
    @synchronized (_inbox) { if (_inbox.count < kMaximumInbox) [_inbox addObject:@[p.displayName, d]]; }
}
- (void)session:(MCSession *)s didReceiveStream:(NSInputStream *)st withName:(NSString *)n fromPeer:(MCPeerID *)p { }
- (void)session:(MCSession *)s didStartReceivingResourceWithName:(NSString *)n fromPeer:(MCPeerID *)p withProgress:(NSProgress *)pr { }
- (void)session:(MCSession *)s didFinishReceivingResourceWithName:(NSString *)n fromPeer:(MCPeerID *)p atURL:(NSURL *)u withError:(NSError *)e { }
@end

static void Note(LabPeer *peer, NSString *text) {
    peer.status = text;
    fprintf(stderr, "[LabPeer] %s\n", text.UTF8String);
}

static LabPeer *gPeer;
static int CopyNames(NSArray<MCPeerID *> *peers, char *buffer, int capacity) {
    NSMutableArray *names = [NSMutableArray array];
    for (MCPeerID *p in peers) [names addObject:p.displayName];
    strlcpy(buffer, [[names componentsJoinedByString:@"\n"] UTF8String], capacity);
    return (int)peers.count;
}
extern "C" {
void LabPeer_Model(char *buffer, int capacity) { strlcpy(buffer, UIDevice.currentDevice.userInterfaceIdiom == UIUserInterfaceIdiomPad ? "iPad" : "iPhone", capacity); }
void LabPeer_Start(const char *name, int host) { [gPeer stop]; gPeer = [[LabPeer alloc] initWithName:[NSString stringWithUTF8String:name] host:host != 0]; }
void LabPeer_Stop() { [gPeer stop]; gPeer = nil; }
void LabPeer_Status(char *buffer, int capacity) { strlcpy(buffer, gPeer.status ? gPeer.status.UTF8String : "off", capacity); }
int LabPeer_Failed() { return gPeer.failed ? 1 : 0; }
int LabPeer_Rooms(char *buffer, int capacity) {
    buffer[0] = 0; if (!gPeer) return 0;
    @synchronized (gPeer.rooms) { return CopyNames([gPeer.rooms copy], buffer, capacity); }
}
void LabPeer_Join(const char *name) {
    NSString *wanted = [NSString stringWithUTF8String:name]; MCPeerID *room = nil;
    @synchronized (gPeer.rooms) { for (MCPeerID *p in gPeer.rooms) if ([p.displayName isEqualToString:wanted]) room = p; }
    if (room) [gPeer.browser invitePeer:room toSession:gPeer.session withContext:nil timeout:15];
}
int LabPeer_Peers(char *buffer, int capacity) { buffer[0] = 0; return gPeer ? CopyNames(gPeer.session.connectedPeers, buffer, capacity) : 0; }
void LabPeer_Send(const void *data, int length, int reliable, const char *to) {
    if (!gPeer) return;
    NSArray *peers = gPeer.session.connectedPeers;
    if (to && to[0]) {
        NSString *wanted = [NSString stringWithUTF8String:to];
        peers = [peers filteredArrayUsingPredicate:[NSPredicate predicateWithBlock:^BOOL(MCPeerID *p, NSDictionary *_) { return [p.displayName isEqualToString:wanted]; }]];
    }
    if (peers.count == 0) return;
    [gPeer.session sendData:[NSData dataWithBytes:data length:length] toPeers:peers
        withMode:reliable ? MCSessionSendDataReliable : MCSessionSendDataUnreliable error:nil];
}
int LabPeer_NextSize() { if (!gPeer) return -1; @synchronized (gPeer.inbox) { return gPeer.inbox.count ? (int)[gPeer.inbox[0][1] length] : -1; } }
int LabPeer_Take(char *from, int fromCapacity, void *data, int capacity) {
    if (!gPeer) return -1;
    @synchronized (gPeer.inbox) {
        if (!gPeer.inbox.count) return -1;
        NSArray *item = gPeer.inbox[0]; NSData *d = item[1];
        if ((int)d.length > capacity) return -1;
        strlcpy(from, [item[0] UTF8String], fromCapacity);
        memcpy(data, d.bytes, d.length);
        [gPeer.inbox removeObjectAtIndex:0];
        return (int)d.length;
    }
}
}
