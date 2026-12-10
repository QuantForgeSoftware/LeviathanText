"""Compare all attempted pages; report CER only for actual complete outputs."""
from pathlib import Path
import json,hashlib,zipfile
HERE=Path(__file__).resolve().parent;ROOT=HERE.parents[2]
M4=HERE.parent/'minimax-m4-hard20-2026-12-09';DS=HERE.parent/'deepseek-v4.1-flash1017-hard20-2026-12-09'
LABELS={'minimaxM4':'MiniMax M4','deepseekV41Flash':'DeepSeek V4.1 Flash 1017','nativeCurrent':'Current native','stock':'Stock Kraken'}
def fmt(x):return f'{x:.2%}' if x is not None else 'Not available'
def main():
 a=json.loads((M4/'sample-counts.json').read_text());b=json.loads((DS/'sample-counts.json').read_text());assert a['evaluationComplete'] and b['evaluationComplete']
 ac={c['id']:c for c in a['cases']};bc={c['id']:c for c in b['cases']};assert set(ac)==set(bc) and len(ac)==20
 for i,x in ac.items():
  y=bc[i]
  for key in ['rank','imageSha256','referenceSha256','layoutSha256','rows']:assert x[key]==y[key],(i,key)
  for arm in ['nativeCurrent','stock']:assert x['scores'][arm]==y['scores'][arm],(i,arm)
 ma=ROOT/'.artifacts/experiments/minimax-m4-hard20-2026-12-09';db=ROOT/'.artifacts/experiments/deepseek-v4.1-flash1017-hard20-2026-12-09'
 rp=json.loads((ma/'run.json').read_text());rq=json.loads((db/'run.json').read_text())
 for key in ['prompt','endpoint','reasoningEffort','maxCompletionTokens','batchSize']:assert rp[key]==rq[key],key
 summary={**a['summary'],'deepseekV41Flash':b['summary']['deepseekV41Flash']};rows=[]
 for c in a['cases']:
  r={k:c[k] for k in ['rank','id','witness','folio','rows','imageSha256','referenceSha256','layoutSha256']};r['scores']={**c['scores'],'deepseekV41Flash':bc[c['id']]['scores']['deepseekV41Flash']};rows.append(r)
 common=[r for r in rows if all(r['scores'][arm]['status']=='success' for arm in LABELS)]
 paired={};wins={}
 for profile in ['caseInsensitive','strict']:
  for arm in LABELS:
   n=sum(r['scores'][arm][profile]['referenceScalars'] for r in common);e=sum(r['scores'][arm][profile]['edits'] for r in common)
   paired.setdefault(arm,{'pages':len(common)})[profile]=dict(edits=e,referenceScalars=n,cer=e/n if n else None)
  diffs=[r['scores']['deepseekV41Flash'][profile]['edits']-r['scores']['minimaxM4'][profile]['edits'] for r in common]
  wins[profile]=dict(deepseekBetter=sum(d<0 for d in diffs),ties=sum(d==0 for d in diffs),minimaxBetter=sum(d>0 for d in diffs))
 result=dict(pagesAttemptedPerModel=20,cropsPerModel=1073,selection=a['selection'],summaryOnEachCompletedSubset=summary,
             sharedCompletePages=len(common),sharedCompletePageIds=[r['id'] for r in common],pairedSummary=paired,pairedModelComparisons=wins,cases=rows,
             sourceCountsSha256={p.parent.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in [M4/'sample-counts.json',DS/'sample-counts.json']},
             sharedPrompt=rp['prompt'],reasoningEffort=rp['reasoningEffort'],maxCompletionTokens=rp['maxCompletionTokens'],
             allPageImageReferenceAndLayoutIdentitiesMatch=True,newNeonCalls=0,
             independentScoresVerified=a['verification']['independentScores']+b['verification']['independentScores'])
 (HERE/'comparison-counts.json').write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n')
 text=['# Difficult-page model comparison','',f'**Both requested models were evaluated on the same 20 pages and 1,073 line crops through OpenCode Go. MiniMax completed {summary["minimaxM4"]["pages"]}/20 pages; DeepSeek completed {summary["deepseekV41Flash"]["pages"]}/20.**','',
       'The sample comprises the 20 highest remaining native case-insensitive CERs in the frozen 789-page benchmark, selected before hosted inference. These are difficult previously evaluated pages, not an unseen or representative holdout.','',
       '## Completion and scores','',
       '| Workflow | Complete pages | CER on its completed pages | Reference scalars scored | Strict CER |','|---|---:|---:|---:|---:|']
 for arm,label in LABELS.items():
  s=summary[arm];x=s['caseInsensitive'];text.append(f'| {label} | {s["pages"]}/20 | {fmt(x["cer"])} | {x["referenceScalars"]:,} | {fmt(s["strict"]["cer"])} |')
 text+=['','The rows above may use different completed-page subsets. Failed or partial pages are **not** silently treated as empty predictions, excluded without disclosure, or assigned an accuracy score. Compare model CER directly only on the shared complete subset below.','',f'## Paired comparison: {len(common)} complete pages','']
 if common:
  text+=['| Workflow | Case-insensitive CER | Errors / reference scalars | Strict CER |','|---|---:|---:|---:|']
  for arm,label in LABELS.items():
   s=paired[arm];x=s['caseInsensitive'];text.append(f'| {label} | {fmt(x["cer"])} | {x["edits"]:,} / {x["referenceScalars"]:,} | {fmt(s["strict"]["cer"])} |')
  w=wins['caseInsensitive'];text+=['',f'DeepSeek was better on {w["deepseekBetter"]} shared pages, MiniMax on {w["minimaxBetter"]}, with {w["ties"]} ties.']
 else:text+=['No whole page completed under both models, so a paired whole-page CER comparison is unavailable.']
 text+=['','## All selected pages','','| Page | M4 CER/status | DeepSeek CER/status | Native CER | Kraken CER |','|---|---:|---:|---:|---:|']
 for r in rows:
  values=[]
  for arm in LABELS:
   s=r['scores'][arm]
   values.append(fmt(s['caseInsensitive']['cer']) if s['status']=='success' else f'Incomplete: {s.get("failure",{}).get("receivedRows",0)}/{r["rows"]} rows')
  text.append('| '+r['id']+' | '+' | '.join(values)+' |')
 text+=['','## Method and limits','',
 'Both models received exactly the same full-resolution PNG crops, prompt, crop order, low reasoning effort, and 32,768-token completion ceiling. No reference text, passage labels or competing OCR were sent to either model. The prompt permits U+FFFD for unreadable characters and empty strings for entirely unreadable lines. Those actual returned readings remain in the score.','',
 'Primary scoring is NFC → Unicode 15 default full case fold → NFC, followed by Unicode scalar Levenshtein distance. Accents, punctuation, spaces and line breaks are retained. Strict NFC CER is secondary. Baselines use the exact saved outputs, rescored on the same references.','',
 'This tests recognition on frozen native line crops. It does not measure fresh layout detection; existing omissions, merged rows, clipping and extra crops remain limitations. A lower error rate does not establish correct scholarly readings. There is no matched fresh Neon run. The 32,768-token ceiling is an experimental request limit, not the models’ maximum supported output capacity.','',
 'M4 needed preflight troubleshooting: high- and low-effort pilots and a single-crop diagnostic exhausted their reasoning budgets. The final shared prompt added explicit illegibility handling before any transcript scores were inspected. All pilot receipts are retained; two interrupted pilot retries did not return final usage.','',
 '## Verification and receipts','',
 f'Independently checked {result["independentScoresVerified"]} available model/baseline scores using Python bit-vector distance and C++ dynamic programming. Final and partial texts were reconstructed from raw response batches and every request payload was reproduced and hash-checked. Both runs verify all 1,073 crop hashes and preserve the seven prior benchmark publication files.','',
 '| Model | Valid transcription batches | Invalid completion receipts | Reported prompt tokens | Reported completion tokens | Billing sources |','|---|---:|---:|---:|---:|---|']
 for d,arm in [(a,'minimaxM4'),(b,'deepseekV41Flash')]:
  text.append(f'| {LABELS[arm]} | {d["successfulRequests"]}/128 | {d["invalidCompletions"]} | {d["usage"].get("prompt_tokens",0):,} | {d["usage"].get("completion_tokens",0):,} | {json.dumps(d["billingSources"],sort_keys=True)} |')
 text+=['','Token totals include saved pilot receipts. M4 has two additional interrupted pilot requests with unknown usage. Provider-reported token and allowance figures are not a verified subscription charge.','',
 '## Files','','- [Comparison counts and hashes](comparison-counts.json)',
 '- [MiniMax numeric evidence](../minimax-m4-hard20-2026-12-09/sample-counts.json)','- [DeepSeek numeric evidence](../deepseek-v4.1-flash1017-hard20-2026-12-09/sample-counts.json)',
 '- [Transcriptions, partial outputs, failure records and numeric evidence](transcriptions-and-counts.zip)','',
 'Raw response receipts and optical inputs are retained under the corresponding `.artifacts/experiments/*hard20-2026-12-09/` directories. Credentials are not included.','']
 (HERE/'README.md').write_text('\n'.join(text))
 members={'comparison-counts.json':(HERE/'comparison-counts.json').read_bytes(),'README.md':(HERE/'README.md').read_bytes(),'minimax-counts.json':(M4/'sample-counts.json').read_bytes(),'deepseek-counts.json':(DS/'sample-counts.json').read_bytes()}
 for folder,name in [(ma,'minimax-m4'),(db,'deepseek-v4.1-flash-1017')]:
  for r in rows:
   for file in ['ocr.json','transcription.txt','partial-ocr.json','failure.json']:
    p=folder/'outputs'/r['id']/file
    if p.exists():members[f'{name}/{r["id"]}/{file}']=p.read_bytes()
 members['manifest.json']=json.dumps({k:hashlib.sha256(v).hexdigest() for k,v in members.items()},indent=2).encode()
 with zipfile.ZipFile(HERE/'transcriptions-and-counts.zip','w',zipfile.ZIP_DEFLATED) as z:
  for n,v in members.items():z.writestr(n,v)
 with zipfile.ZipFile(HERE/'transcriptions-and-counts.zip') as z:
  assert z.testzip() is None
  for n,h in json.loads(z.read('manifest.json')).items():assert hashlib.sha256(z.read(n)).hexdigest()==h
 for folder,arm in [(M4,'minimaxM4'),(DS,'deepseekV41Flash')]:
  folder.joinpath('README.md').write_text(f'# {LABELS[arm]}: 20 difficult pages\n\nEvaluated all 20 pages through OpenCode Go; {summary[arm]["pages"]}/20 produced complete transcriptions. Both requested models used the same 1,073 line crops and prompt.\n\nSee the [paired comparison and methods](../hard20-model-comparison-2026-12-09/README.md), [numeric evidence](sample-counts.json), [runner](run_sample.py) and [independent scorer](score_sample.py).\n')
 print(json.dumps({'summaryOnEachCompletedSubset':summary,'pairedSummary':paired,'pairedModelComparisons':wins,'verifiedArchiveMembers':len(members)},indent=2))
if __name__=='__main__':main()
