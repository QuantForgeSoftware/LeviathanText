from pathlib import Path
import collections,hashlib,json,sys,zipfile
base=Path(__file__).resolve().parent
if len(sys.argv)>1:
 z=zipfile.ZipFile(sys.argv[1]);assert z.testzip() is None;load=z.read;manifest=json.loads(load('manifest.json'));assert set(z.namelist())==set(manifest)|{'manifest.json'}
else:load=lambda n:(base/n).read_bytes();manifest=json.loads(load('manifest.json'))
for n,h in manifest.items():assert hashlib.sha256(load(n)).hexdigest()==h,n
j=json.loads(load('benchmark-counts.json'));canonical=json.loads(load('updated-casefold-counts.json'));ledger=json.loads(load('current-ledger.json'))['cases'];cs=j['cases'];assert len(cs)==789 and set(cs)==set(ledger);assert len({c['imageSha256'] for c in cs.values()})==789
assert sum(c['referenceCasefoldScalars'] for c in cs.values())==907154
assert sum(c['referenceStrictScalars'] for c in cs.values())==906951
for arm,s in canonical['summary'].items():
 rows=[c for c in cs.values() if c['arms'][arm]['status']=='success'];assert len(rows)==s['scoredPages'];assert dict(collections.Counter(c['arms'][arm]['status'] for c in cs.values()))==s['coverage']
 for denominator,edit,nkey,ekey,cer in [('referenceCasefoldScalars','caseInsensitiveEdits','referenceScalars','caseInsensitiveEdits','caseInsensitiveCER'),('referenceStrictScalars','strictEdits','strictReferenceScalars','strictEdits','strictCER')]:
  n=sum(c[denominator] for c in rows);e=sum(c['arms'][arm][edit] for c in rows);assert n==s[nkey] and e==s[ekey] and abs(e/n-s[cer])<1e-12
prior=json.loads(load('prior-v11-counts.json'));policy=json.loads(load('final-policy.json'))['cases']
for i,c in cs.items():
 for arm,a in canonical['cases'][i]['arms'].items():
  assert a['status']==c['arms'][arm]['status']
  if a['status']=='success':assert (a['caseInsensitiveEdits'],a['strictEdits'],a['ocrSha256'])==(c['arms'][arm]['caseInsensitiveEdits'],c['arms'][arm]['strictEdits'],c['arms'][arm]['ocrSha256'])
 a=c['arms']['nativeCurrent'];r=ledger[i];assert (r['casefoldEdits'],r['edits'],r['ocrSha256'])==(a['caseInsensitiveEdits'],a['strictEdits'],a['ocrSha256']);assert canonical['cases'][i]['arms']['stock']==prior['cases'][i]['arms']['stock']
 assert canonical['cases'][i]['arms']['nativeCurrentBeforeClosest15']==prior['cases'][i]['arms']['nativeCurrent']
 if i in policy:assert policy[i]['chosenLayoutSha256']==r['effectiveLayoutSha256'] and policy[i]['manifestSha256']==r['manifestSha256'] and policy[i]['expectedRows']==r['rows']
 else:assert r['ocrSha256']==r['oldOCRSha256']
s=json.loads(load('composite-summary.json'));assert s['casefoldWins']==15 and s['casefoldTies']==774 and s['casefoldLosses']==[]
assert all(ledger[i]['weightsSha256']==c['weightsSha256'] for i,c in json.loads(load('prior-model-pins.json')).items())
hist=json.loads(load('historical-casefold-counts.json'));assert hist['newCalls']==hist['newSpendUsd']==0
for cohort,arms in hist['summary'].items():
 for arm,s in arms.items():
  rows=[r for r in hist['cases'] if r['cohort']==cohort and r['arm']==arm];assert len(rows)==s['pages']
  for d,e,nk,ek in [('referenceCasefoldScalars','caseInsensitiveEdits','referenceScalars','caseInsensitiveEdits'),('referenceStrictScalars','strictEdits','strictReferenceScalars','strictEdits')]:assert sum(r[d] for r in rows)==s[nk] and sum(r[e] for r in rows)==s[ek]
print('Verified 789 unique images, primary/strict totals, all model pins, 15 repairs, 774 exact cached outputs, unchanged Kraken, historical sums, and ZIP hashes.')

# Morpheus update: exact 177-rerun + 612-saved composition, no best-of selection.
m=json.loads(load('morpheus-counts.json'))
old={r['id']:r for r in json.loads(load('morpheus-first-pass-pages.json'))}
rerun={r['id']:r for r in json.loads(load('morpheus-rerun177-pages.json'))}
scope=json.loads(load('morpheus-rerun177-scope.json'))
prior_generation=json.loads(load('morpheus-first-pass-generation.json'))
rerun_generation=json.loads(load('morpheus-rerun177-generation.json'))
gens=[{r['id']:r for r in g['pages']} for g in [prior_generation,rerun_generation]]
assert len(old)==789 and len(rerun)==177 and set(old)==set(cs)
assert set(rerun)=={r['id'] for r in scope['cases']}=={i for i,r in old.items() if r['caseInsensitive']['candidateVsRaw']=='worse'}
assert scope['sourceSha256']==hashlib.sha256(load('morpheus-first-pass-pages.json')).hexdigest()
assert rerun_generation['scopeSha256']==hashlib.sha256(load('morpheus-rerun177-scope.json')).hexdigest()
assert prior_generation['rawLedgerSha256']==rerun_generation['rawLedgerSha256']
rows=m['pages'];assert len(rows)==789 and {r['id'] for r in rows}==set(cs)
assert len({r['imageSha256'] for r in rows})==789
assert dict(collections.Counter(r['resultSource'] for r in rows))=={'rerun177':177,'saved612':612}
for r in rows:
 i=r['id'];b=cs[i];o=old[i];is_rerun=i in rerun;s=rerun[i] if is_rerun else o;g=gens[is_rerun][i]
 assert r['resultSource']==('rerun177' if is_rerun else 'saved612')
 assert all(r[k]==b[k]==o[k] for k in ['witness','folio','cohort','imageSha256'])
 assert r['rawOCRSha256']==o['rawOCRSha256']==b['arms']['nativeCurrent']['ocrSha256']==g['sourceOCRSha256']
 assert r['krakenOCRSha256']==o['krakenOCRSha256']==b['arms']['stock']['ocrSha256']
 assert r['candidateTextSha256']==g['candidateTextSha256']==s['candidateTextSha256' if is_rerun else 'candidateTextFileSha256']
 assert r['spacesInserted']==g['splitSuggestions']
 assert r['generation']=={k:g[k] for k in ['lines','tokens','direct','recovered','unparsed']}
 for profile,denom in [('caseInsensitive','referenceCasefoldScalars'),('strict','referenceStrictScalars')]:
  a=r[profile];q=s[profile]
  assert a['referenceScalars']==q['referenceScalars']==b[denom]
  assert a['rawEdits']==q['rawEdits']==b['arms']['nativeCurrent'][profile+'Edits']
  assert a['krakenEdits']==q['krakenEdits']==b['arms']['stock'][profile+'Edits']
  assert a['morpheusEdits']==q['guardedMorpheusEdits' if is_rerun else 'candidateEdits']
  for arm,label in [('raw','Raw'),('kraken','Kraken')]:
   delta=a['morpheusEdits']-a[arm+'Edits'];assert a['morpheusVs'+label]==('better' if delta<0 else 'tie' if delta==0 else 'worse')
def verify_group(rows,summary):
 for profile,s in summary.items():
  assert len(rows)==s['pages']
  den=sum(r[profile]['referenceScalars'] for r in rows);assert den==s['referenceScalars']
  for arm in ['raw','morpheus','kraken']:
   edits=sum(r[profile][arm+'Edits'] for r in rows);assert edits==s['edits'][arm] and abs(edits/den-s['cer'][arm])<1e-12
  for key in ['morpheusVsRaw','morpheusVsKraken']:assert dict(collections.Counter(r[profile][key] for r in rows))==s[key]
verify_group(rows,m['summary'])
for group,field in [('byWitness','witness'),('byCohort','cohort'),('bySource','resultSource')]:
 assert set(m[group])=={r[field] for r in rows}
 for value,s in m[group].items():verify_group([r for r in rows if r[field]==value],s)
for key in ['lines','tokens','direct','recovered','unparsed']:assert sum(r['generation'][key] for r in rows)==m['generationTotals'][key]
assert sum(r['spacesInserted'] for r in rows)==m['generationTotals']['spacesInserted']
assert sum(r['spacesInserted']>0 for r in rows)==m['generationTotals']['changedPages']
assert m['summary']['caseInsensitive']['edits']=={'raw':185153,'morpheus':185036,'kraken':457350}
assert m['summary']['strict']['edits']=={'raw':190507,'morpheus':190390,'kraken':461254}
assert m['summary']['caseInsensitive']['morpheusVsRaw']=={'better':57,'tie':732}
assert m['summary']['caseInsensitive']['morpheusVsKraken']=={'better':789}
print('Verified Morpheus: exactly 177 reruns + 612 saved results, all 789 image/source bindings, subgroup totals, 57 improvements / 732 ties vs raw, and 789 wins vs Kraken.')


# Scholarly capabilities: validate separate saved cohorts without pooling into OCR CER.
feature=json.loads(load('feature-evidence.json'))
for name,h in feature['sources'].items():assert hashlib.sha256(load(name)).hexdigest()==h
lookup=json.loads(load('new-testament-lookup-unseen-2026-12-07-counts.json'))
assist=json.loads(load('new-testament-assisted-review-2026-12-08-counts.json'))
alignment=json.loads(load('witness-close-alignment-2026-12-06-counts.json'))
assert feature['historicalAssistedReviewSourceSha256']==assist['candidateSourceSha256']
assert feature['passage']==lookup['totals']
for scope in ['primary','paired','control']:
 pages=[p for p in lookup['pages'] if p['scope']==scope];s=lookup['totals'][scope]
 assert len(pages)==s['inputs'] and sum(p['rows'] for p in pages)==s['rows']
 assert sum(p['originalTextExact'] for p in pages)==s['exactOriginalTexts']
 assert sum(p['predicted'] is not None for p in pages)==s['passedRanges']
 assert sum(p['kind']=='exact' for p in pages)==s['boundaryExact']
 assert sum(p['predicted'] is None for p in pages)==s['abstained']
 assert sum((p['predicted'] or {}).get('candidateDifferences',0) for p in pages)==s['candidateDifferences']
primary=lookup['totals']['primary']
assert (primary['inputs'],primary['passedRanges'],primary['boundaryExact'],primary['abstained'],primary['candidateDifferences'])==(23,10,6,13,1579)
assert lookup['totals']['control']['inputs']==lookup['totals']['control']['abstained']==6
v=lookup['variants'];rows=v['rows'];assert len(rows)==v['loci']==29
assert dict(collections.Counter(r['savedOcr'] for r in rows))==v['savedOcr']
assert dict(collections.Counter(r['lookupFlag'] for r in rows))==v['lookupFlags']
assert dict(collections.Counter(r['lookupFlag'] for r in rows if r['savedOcr']=='identifiable'))==v['identifiableAndFlagged']
assert (v['savedOcr']['identifiable'],v['lookupFlags']['full'],v['lookupFlags']['partial'])==(11,2,3)
assert feature['variantLoci']=={k:val for k,val in v.items() if k not in ['rows','agreementControl']}
a=assist['replay'];ap=assist['pages'];assert len(ap)==a['inputs']==32
assert sum(p['rows'] for p in ap)==a['rows']==1761
assert sum(p['exactRawDocument'] for p in ap)==a['exactRawDocuments']==32
assert sum(p['exactAssistedLines'] for p in ap)==a['exactAssistedReadings']==32
assert sum(p['differences'] for p in ap)==a['differencesRetained']==1620
assert a['corrections']==assist['newOcrRequests']==assist['providerRequests']==0
assert feature['preservation']==a
assert {p['id'] for p in ap}=={p['id'] for p in lookup['pages']}
lk={p['id']:p for p in lookup['pages']}
for p in ap:
 assert p['archivedSourceSha256']==lk[p['id']]['sourceSha256']
 assert p['sourceTextSha256']==lk[p['id']]['sourceTextSha256']
ar=alignment['validation']
assert len(ar)==2 and sum(c['reviewedRows'] for c in ar)==125
assert sum(c['possible']['correct'] for c in ar)==106
assert sum(c['possible']['wrong'] for c in ar)==0
assert feature['alignment']=={'heldCases':2,'reviewedReferenceRows':125,'correctPossiblePairs':106,'wrongPossiblePairs':0}
assert feature['comparisonScope']['variantHeadToHeadPerformed'] is False
print('Verified separate scholarly evidence: 23 passage sides, 29 variant loci, 32 preserved inputs, and 106 correct reference-line proposals across 125 held rows.')


# Runtime GNT selection: separate controlled feature validation, not a new CER study.
runtime=json.loads(load('new-testament-runtime-reference-2026-12-08-counts.json'))
assert feature['currentSourceSha256']==runtime['sourceSha256']
assert runtime['bundledReferenceSha256']==assist['referenceSha256']==lookup['referenceSha256']
assert runtime['bundledVerses']==7958
assert runtime['runtimeReferenceSelectorImplemented'] is True and runtime['customBuildRequired'] is False
assert feature['referenceBase']['runtimeReferenceSelectorImplemented'] is True
assert feature['referenceBase']['customBuildRequired'] is False
assert runtime['newOcrRequests']==runtime['providerRequests']==0 and runtime['benchmarkScoresChanged'] is False
for name,passed,skipped in [('application-full',1031,3),('cli-full',814,5),('api-focused',3,0)]:
    result=runtime['validation'][name]
    assert result['passed']==passed and result['skipped']==skipped and result['failed']==0
assert runtime['validation']['browser-full']['passed']==1452
assert runtime['validation']['browser-full']['failed']==0
assert runtime['validation']['productionBuild']['passed'] is True
print('Verified runtime GNT selection evidence: app/API/CLI support, exact reference identity, controlled alternate-reference tests, and unchanged historical benchmark scores.')
