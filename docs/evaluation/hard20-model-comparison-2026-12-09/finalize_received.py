"""Finalize a fully attempted run; keep incomplete pages explicitly unscored."""
from pathlib import Path
import base64,hashlib,json,sys

def sha(p):return hashlib.sha256(Path(p).read_bytes()).hexdigest()
def write(p,j):p.write_text(json.dumps(j,ensure_ascii=False,indent=2)+'\n')

REPORTED_MODEL_IDS = {
 'minimax-m4': {'minimax-m4', 'MiniMax-M4', 'minimax/MiniMax-M4'},
 'deepseek-v4.1-flash': {'deepseek-v4.1-flash', 'DeepSeek-V4.1-Flash-1017', 'deepseek/deepseek-v4.1-flash-1017'},
}
def main():
 b=Path(sys.argv[1]).resolve();allow_pending='--allow-pending' in sys.argv[2:];f=json.loads((b/'selection.private.json').read_text());protocol=json.loads((b/'run.json').read_text());contract=sha(b/'run.json');pages=[]
 for c in f['cases']:
  cropdir=b/'crops'/c['id'];receipt=json.loads((cropdir/'receipt.json').read_text());groups=[];group=[];size=0
  for r in receipt['rows']:
   assert sha(cropdir/r['file'])==r['pngSha256']
   if len(group)==9 or size+r['bytes']>12*1024*1024:groups.append(group);group=[];size=0
   group.append(r);size+=r['bytes']
  if group:groups.append(group)
  restored=[];missing=[];valid=0;attempted=0;model_responses=0
  for crops in groups:
   first=crops[0]['row'];folder=b/'responses'/c['id'];p=folder/f'batch-{first:04d}.json'
   if not p.exists():
    attempts=[json.loads(q.read_text()) for q in folder.glob(f'batch-{first:04d}.attempt-*.json')]
    attempts=[a for a in attempts if a.get('runSha256')==contract]
    if not attempts:
     assert allow_pending,('Batch not yet attempted',c['id'],first)
     missing.append(dict(firstRow=first,rows=len(crops),cause='not-attempted',pending=True));continue
    attempted+=1;a=max(attempts,key=lambda a:a['attempt']);model_responses+=a.get('httpStatus')==200
    quota=a.get('response',{}).get('error',{}).get('type')=='GoUsageLimitError';pending=quota or a.get('httpStatus') in (401,403)
    missing.append(dict(firstRow=first,rows=len(crops),httpStatus=a.get('httpStatus'),error=a.get('error'),cause='quota' if quota else 'access' if pending else 'invalid-completion' if a.get('httpStatus')==200 else 'provider-error',pending=pending,finishReasons=[x.get('finish_reason') for x in a.get('response',{}).get('choices',[])]));continue
   a=json.loads(p.read_text());assert a['runSha256']==contract and a['httpStatus']==200
   assert a['cropSha256']==[r['pngSha256'] for r in crops]
   content=[{'type':'text','text':protocol['prompt']}]
   content.extend({'type':'image_url','image_url':{'url':'data:image/png;base64,'+base64.b64encode((cropdir/r['file']).read_bytes()).decode(),'detail':'high'}} for r in crops)
   req=dict(model=protocol['model'],messages=[{'role':'user','content':content}],reasoning_effort=protocol['reasoningEffort'],max_completion_tokens=protocol['maxCompletionTokens'],stream=False)
   assert hashlib.sha256(json.dumps(req,ensure_ascii=False).encode()).hexdigest()==a['requestSha256']
   response=a['response'];assert response['model'] in REPORTED_MODEL_IDS.get(protocol['model'], {protocol['model']});choice,=response['choices'];assert choice['finish_reason']=='stop';text=choice['message']['content'].strip()
   if text.startswith('```') and text.endswith('```'):text=text.split('\n',1)[1].rsplit('```',1)[0].strip()
   values=json.loads(text);assert values==a['lines'] and len(values)==len(crops) and all(isinstance(x,str) for x in values)
   restored.extend(dict(bbox=r['bbox'],text=t,row=r['row']) for r,t in zip(crops,values));valid+=1;attempted+=1;model_responses+=1
  dest=b/'outputs'/c['id'];dest.mkdir(parents=True,exist_ok=True)
  output=dict(model=protocol['model'],provider='opencode-go',imageSha256=c['imageSha256'],layoutSha256=c['native']['effectiveLayoutSha256'],lines=restored)
  status='pending' if any(x['pending'] for x in missing) else 'incomplete' if missing else 'complete'
  if missing:
   assert not (dest/'ocr.json').exists(),'Incomplete page has a conflicting full output'
   write(dest/'partial-ocr.json',output);write(dest/'failure.json',dict(id=c['id'],status=status,expectedRows=c['native']['rows'],receivedRows=len(restored),missingBatches=missing))
  else:
   assert len(restored)==c['native']['rows'];write(dest/'ocr.json',output);(dest/'transcription.txt').write_text('\n'.join(r['text'] for r in restored))
  pages.append(dict(id=c['id'],status=status,expectedRows=c['native']['rows'],receivedRows=len(restored),batches=len(groups),attemptedBatches=attempted,modelResponseBatches=model_responses,validBatches=valid,missingBatches=missing))
 result=dict(model=protocol['model'],pagesTotal=len(pages),pagesAttempted=sum(p['attemptedBatches']>0 for p in pages),pagesWithModelResponses=sum(p['modelResponseBatches']>0 for p in pages),pagesComplete=sum(p['status']=='complete' for p in pages),batchesTotal=sum(p['batches'] for p in pages),batchesAttempted=sum(p['attemptedBatches'] for p in pages),pendingBatches=sum(x['pending'] for p in pages for x in p['missingBatches']),validBatches=sum(p['validBatches'] for p in pages),rowsReceived=sum(p['receivedRows'] for p in pages),requestPayloadsReconstructedAndVerified=True,pages=pages)
 write(b/'finalization.json',result);print(json.dumps({k:v for k,v in result.items() if k!='pages'},indent=2))
if __name__=='__main__':main()
