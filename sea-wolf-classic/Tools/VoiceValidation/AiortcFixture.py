import argparse, asyncio, json, math
from fractions import Fraction
import numpy as np
from aiohttp import web
from aiortc import RTCPeerConnection, RTCConfiguration, RTCSessionDescription, MediaStreamTrack
from av import AudioFrame
pcs=set()
language_mode='supported'
stats={'frames':0,'loud_frames':0,'quiet_frames':0,'ready':False,'pings':0,'track_status':[]}
class SilentAudio(MediaStreamTrack):
    kind='audio'
    def __init__(self): super().__init__(); self.pts=0
    async def recv(self):
        await asyncio.sleep(.02)
        frame=AudioFrame.from_ndarray(np.zeros((1,960),dtype=np.int16),format='s16',layout='mono')
        frame.sample_rate=48000; frame.pts=self.pts; frame.time_base=Fraction(1,48000); self.pts+=960
        return frame
async def consume(track):
    try:
        while True:
            frame=await track.recv()
            samples=frame.to_ndarray().astype(np.float64)
            rms=float(np.sqrt(np.mean(samples*samples)))/32768
            stats['frames']+=1
            if rms>.01: stats['loud_frames']+=1
            else: stats['quiet_frames']+=1
            stats['last_rms']=rms
            if len(stats.setdefault('first_rms',[]))<20: stats['first_rms'].append(rms)
            if rms>.01 and len(stats.setdefault('loud_details',[]))<3:
                channels=len(frame.layout.channels)
                mono=samples.reshape(-1,channels)[:,0]
                phase=np.arange(len(mono))*2*math.pi*440/48000
                correlation=(np.dot(mono,np.sin(phase))**2+np.dot(mono,np.cos(phase))**2)**.5/(np.linalg.norm(mono)*np.sqrt(len(mono)/2)+1e-12)
                stats['loud_details'].append({'frame':stats['frames'],'rms':rms,'max':float(np.max(np.abs(mono))),'samples':mono[:16].tolist(),'sine440_correlation':correlation})
    except Exception: pass
async def offer(request):
    data=await request.json()
    language=data.get('request_data', {}).get('language')
    if language not in ('en', 'fr'):
        raise web.HTTPBadRequest(text='Expected request_data.language en or fr')
    stats.setdefault('offer_languages', []).append(language)
    pc=RTCPeerConnection(RTCConfiguration(iceServers=[])); pcs.add(pc)
    @pc.on('datachannel')
    def channel_open(channel):
        @channel.on('message')
        def message(value):
            nonlocal language
            if isinstance(value,str) and value.startswith('ping'): stats['pings']+=1; return
            obj=json.loads(value)
            if obj.get('type')=='client-ready' and obj.get('label')=='rtvi-ai':
                stats['ready']=True
                channel.send(json.dumps({'label':'rtvi-ai','type':'bot-ready','id':obj['id'],'data':{'version':'2.1.0'}}))
            if obj.get('type') == 'client-message' and obj.get('label') == 'rtvi-ai':
                packet = obj.get('data', {})
                command = packet.get('t')
                stats.setdefault('language_requests', []).append(command)
                if language_mode != 'supported' and command in ('get-language', 'set-language'):
                    if language_mode == 'reject':
                        channel.send(json.dumps({'label': 'rtvi-ai', 'type': 'error-response',
                                                 'id': obj['id'], 'data': {'error': 'Unsupported custom message'}}))
                    return
                if command == 'get-language':
                    result = {'ok': True, 'status': 'ready'}
                elif command == 'set-language' and packet.get('d', {}).get('language') in ('en', 'fr'):
                    selected = packet['d']['language']
                    result = {'ok': True, 'status': 'applied', 'changed': language != selected}
                    language = selected
                    stats.setdefault('language_changes', []).append(language)
                else:
                    return
                result.update(language=language, pending_language=None)
                channel.send(json.dumps({'label': 'rtvi-ai', 'type': 'server-response', 'id': obj['id'],
                                         'data': {'t': command, 'd': result}}))
            if obj.get('type')=='signalling': stats['track_status'].append(obj.get('message',{}).get('enabled'))
    @pc.on('track')
    def track_added(track):
        if track.kind=='audio': asyncio.create_task(consume(track))
    await pc.setRemoteDescription(RTCSessionDescription(sdp=data['sdp'],type=data['type']))
    pc.addTrack(SilentAudio())
    await pc.setLocalDescription(await pc.createAnswer())
    return web.json_response({'sdp':pc.localDescription.sdp,'type':pc.localDescription.type,'pc_id':'synthetic-fixture'})
async def get_stats(request): return web.json_response(stats)
async def shutdown(app):
    await asyncio.gather(*(pc.close() for pc in list(pcs)))
app=web.Application(); app.router.add_post('/api/offer',offer); app.router.add_get('/stats',get_stats); app.on_shutdown.append(shutdown)
if __name__ == '__main__':
    parser=argparse.ArgumentParser(description='Synthetic WebRTC fixture; never starts a real Pipecat agent.')
    parser.add_argument('--host',default='127.0.0.1')
    parser.add_argument('--port',type=int,default=17860)
    parser.add_argument('--language-mode', choices=('supported', 'ignore', 'reject'), default='supported')
    args=parser.parse_args()
    language_mode=args.language_mode
    print(f'SYNTHETIC AIORTC FIXTURE; NO REAL BOT; {args.host}:{args.port}',flush=True)
    web.run_app(app,host=args.host,port=args.port,print=None)