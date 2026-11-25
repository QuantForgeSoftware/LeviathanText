import test from 'node:test';
import assert from 'node:assert/strict';
import {mkdtempSync,writeFileSync,rmSync,existsSync} from 'node:fs';
import {tmpdir} from 'node:os';
import {join} from 'node:path';
import {gzipSync} from 'node:zlib';
import * as replay from '../reproduce-source-library.mjs';

const ref=(slug='p',text='ἄλφα')=>({slug,text_included:true,reference_text:text,reference_sha256:replay.sha256(Buffer.from(text))});
const run=(overrides={})=>({run_id:'batch',slug:'p',model:'model@provider',run_index:1,source:'api',raw_text:'α',aligned:true,cer:0.1,...overrides});
const scored=(slug,accuracy,aligned=true)=>({slug,status:'rescored',score:{aligned,charAccuracy:accuracy,charAccuracyWindowed:accuracy-0.1}});
function fixture(t){const dir=mkdtempSync(join(tmpdir(),'lt-source-library-regression-'));t.after(()=>rmSync(dir,{recursive:true,force:true}));return dir;}
function packageFixture(dir,changes={}){
 const content={'v0.3/pages.jsonl':'{"slug":"p"}\n','v0.3/references.jsonl':'{"slug":"p"}\n','v0.3/runs.jsonl':'{"slug":"p","raw_text":"α"}\n',...changes};
 for(const [name,value] of Object.entries(content))writeFileSync(join(dir,name.replaceAll('/','__')+(name.endsWith('/runs.jsonl')?'.gz':'')),name.endsWith('/runs.jsonl')?gzipSync(Buffer.from(value)):value);
 writeFileSync(join(dir,'checksums.txt'),Object.entries(content).map(([name,value])=>`${replay.sha256(Buffer.from(value))}  ${name}`).join('\n')+'\n');
 return content;
}

test('included references require the exact UTF-8 hash before normalization',()=>{
 replay.validateReferences([ref()]);
 assert.throws(()=>replay.validateReferences([{...ref(),reference_text:'αλφα'}]),/hash mismatch/);
 assert.throws(()=>replay.validateReferences([{...ref(),reference_text:'α\u0301λφα'}]),/hash mismatch/);
});
test('withheld reference remains null and never requires recovery',()=>{
 replay.validateReferences([{slug:'w',text_included:false,reference_text:null,reference_sha256:'unavailable-exact-source-hash'}]);
 assert.throws(()=>replay.validateReferences([{slug:'w',text_included:false,reference_text:'recovered'}]),/Unexpected withheld/);
});
test('duplicate or missing reference identity refuses',()=>{
 assert.throws(()=>replay.validateReferences([ref(),ref()]),/duplicate/);
 assert.throws(()=>replay.validateReferences([{...ref(),slug:''}]),/Missing/);
});
test('deduplication preserves first observation and original row indexes',()=>{
 const first=run({cer:0.0009}),second=run({cer:0.0019});
 const result=replay.deduplicate([first,run({slug:'other'}),second]);
 assert.equal(result.kept.length,2);assert.equal(result.kept[0].cer,0.0009);
 assert.equal(result.kept[0].inputIndex,0);assert.equal(result.kept[1].inputIndex,1);
 assert.equal(result.duplicates[0].first,0);assert.equal(result.duplicates[0].index,2);
 assert.equal(first.inputIndex,undefined);
});
test('same-key conflicting raw text is not silently collapsed',()=>{
 assert.throws(()=>replay.deduplicate([run(),run({raw_text:'β'})]),/Conflicting duplicate/);
});
test('batch, arm and repetition each remain part of the observation key',()=>{
 const result=replay.deduplicate([run(),run({run_id:'batch2'}),run({model:'model@other'}),run({run_index:2})]);
 assert.equal(result.kept.length,4);assert.equal(result.duplicates.length,0);
});
test('malformed observation key refuses',()=>{
 for(const bad of [{run_id:null},{model:5},{slug:null},{run_index:1.5}])assert.throws(()=>replay.deduplicate([run(bad)]),/Invalid row key/);
});
test('alignment denominator excludes withheld but retains failed alignment',()=>{
 const result=replay.summarize([scored('p',1),scored('p',0.8),scored('q',0.3,false),{slug:'w',status:'reference-withheld',score:null}]);
 assert.equal(result.rows,4);assert.equal(result.pages,3);assert.equal(result.rescored,3);assert.equal(result.withheld,1);assert.equal(result.aligned,2);
 assert.equal(result.alignmentRateAmongScorable,2/3);assert.equal(result.alignedRunMeanAccuracy,0.9);assert.equal(result.zeroForUnalignedMeanUtility,1.8/3);
});
test('page macro and observation mean have different explicit weighting',()=>{
 const result=replay.summarize([scored('p',1),scored('p',1),scored('q',0.4)]);
 assert.ok(Math.abs(result.alignedRunMeanAccuracy-0.8)<1e-12);assert.ok(Math.abs(result.alignedPageMacroAccuracy-0.7)<1e-12);
 assert.ok(Math.abs(result.alignedPageMacroWindowedAccuracy-0.6)<1e-12);
});
test('empty or entirely withheld summary has no invented score or denominator',()=>{
 for(const rows of [[],[{slug:'p',status:'reference-withheld',score:null}]]){
 const result=replay.summarize(rows);assert.equal(result.alignmentRateAmongScorable,null);assert.equal(result.alignedRunMeanAccuracy,null);assert.equal(result.alignedPageMacroAccuracy,null);assert.equal(result.zeroForUnalignedMeanUtility,null);
 }
});
test('untrusted scorer refuses before importing executable or creating outputs',async t=>{
 const dir=fixture(t),scorer=join(dir,'untrusted.mjs'),marker=join(dir,'executed');
 writeFileSync(scorer,`import {writeFileSync} from 'node:fs';writeFileSync(${JSON.stringify(marker)},'bad');`);
 await assert.rejects(replay.reproduce(dir,scorer,join(dir,'output')),/Unpinned scorer/);assert.equal(existsSync(marker),false);assert.equal(existsSync(join(dir,'output')),false);
});
test('all required logical input bytes are checksum verified',t=>{
 const dir=fixture(t),content=packageFixture(dir);const verified=replay.readVerifiedInputs(dir);
 assert.equal(verified.size,3);for(const [name,value]of Object.entries(content))assert.equal(verified.get(name.replaceAll('/','__')).toString(),value);
 writeFileSync(join(dir,'v0.3__pages.jsonl'),'tampered');assert.throws(()=>replay.readVerifiedInputs(dir),/checksum mismatch/);
});
test('valid plain runs cannot shadow a modified consumed gzip',t=>{
 const dir=fixture(t),content=packageFixture(dir);writeFileSync(join(dir,'v0.3__runs.jsonl'),content['v0.3/runs.jsonl']);
 writeFileSync(join(dir,'v0.3__runs.jsonl.gz'),gzipSync(Buffer.from('modified gzip')));
 assert.throws(()=>replay.readVerifiedInputs(dir),/checksum mismatch/);
});
test('missing required checksum refuses even when input exists',t=>{
 const dir=fixture(t),content=packageFixture(dir);
 writeFileSync(join(dir,'checksums.txt'),Object.entries(content).filter(([name])=>!name.endsWith('/runs.jsonl')).map(([name,value])=>`${replay.sha256(Buffer.from(value))}  ${name}`).join('\n')+'\n');
 assert.throws(()=>replay.readVerifiedInputs(dir),/Missing required checksum/);
});
test('duplicate checksum declarations and path traversal refuse',t=>{
 const dir=fixture(t),content=packageFixture(dir);const line=`${replay.sha256(Buffer.from(content['v0.3/pages.jsonl']))}  v0.3/pages.jsonl\n`;
 writeFileSync(join(dir,'checksums.txt'),line+line);assert.throws(()=>replay.readVerifiedInputs(dir),/Duplicate checksum/);
 writeFileSync(join(dir,'checksums.txt'),`${'a'.repeat(64)}  ../private\n`);assert.throws(()=>replay.readVerifiedInputs(dir),/Invalid checksum path/);
});

const withheld=(slug='private-p',text='generated private reference')=>({slug,text_included:false,reference_text:null,reference_sha256:replay.sha256(Buffer.from(text)),source_url:'https://example.invalid/primary'});
const recovery=(original,text='generated private reference')=>({slug:original.slug,reference_text:text,reference_sha256:original.reference_sha256,source_url:original.source_url,provenance:{sourceSha256:'a'.repeat(64),termsAssessment:'Generated test fixture; no external source used.'}});
test('private recovery requires exact original reference SHA and exact UTF-8 text',()=>{
 const original=withheld(),entry=recovery(original);assert.equal(replay.validatePrivateReferences([original],{references:[entry]}).get(original.slug),entry.reference_text);
 assert.throws(()=>replay.validatePrivateReferences([original],{references:[{...entry,reference_text:'modified'}]}),/hash mismatch/);
 assert.throws(()=>replay.validatePrivateReferences([original],{references:[{...entry,reference_sha256:'b'.repeat(64)}]}),/hash mismatch/);
});
test('private recovery refuses unknown, duplicate and already-published identities',()=>{
 const original=withheld(),entry=recovery(original);
 assert.throws(()=>replay.validatePrivateReferences([original],{references:[{...entry,slug:'unknown'}]}),/identity/);
 assert.throws(()=>replay.validatePrivateReferences([original],{references:[entry,entry]}),/identity/);
 assert.throws(()=>replay.validatePrivateReferences([{...original,text_included:true}],{references:[entry]}),/identity/);
});
test('private recovery refuses absent provenance and non-HTTPS source',()=>{
 const original=withheld(),entry=recovery(original);
 for(const bad of [{provenance:null},{provenance:undefined},{source_url:'http://example.invalid/primary'},{source_url:null}])assert.throws(()=>replay.validatePrivateReferences([original],{references:[{...entry,...bad}]}),/provenance/);
});
test('private recovery preserves original withholding and every original field',()=>{
 const original=withheld(),published=ref('published'),untouched=withheld('unrecovered','other generated passage');const refs=[original,published,untouched];const before=JSON.stringify(refs);Object.freeze(original);Object.freeze(published);Object.freeze(untouched);Object.freeze(refs);
 const result=replay.validatePrivateReferences(refs,{references:[recovery(original)]});assert.equal(result.size,1);assert.equal(result.has(untouched.slug),false);assert.equal(JSON.stringify(refs),before);assert.equal(original.reference_text,null);assert.equal(original.text_included,false);
});
test('empty private overlay does not invent or recover references',()=>{
 assert.equal(replay.validatePrivateReferences([withheld()],{references:[]}).size,0);
 for(const bad of [null,{}, {references:null}])assert.throws(()=>replay.validatePrivateReferences([withheld()],bad),/Invalid private reference overlay/);
});
test('private overlay pin refuses wrong or absent hash before JSON use',t=>{
 const dir=fixture(t),path=join(dir,'overlay.json'),original=withheld();const content=JSON.stringify({references:[recovery(original)]});writeFileSync(path,content);
 assert.throws(()=>replay.readPrivateReferences([original],path,'a'.repeat(64)),/SHA-256 mismatch/);
 assert.throws(()=>replay.readPrivateReferences([original],path,null),/SHA-256 mismatch/);
 assert.equal(replay.readPrivateReferences([original],path,replay.sha256(Buffer.from(content))).size,1);
 writeFileSync(path,'not valid JSON');assert.throws(()=>replay.readPrivateReferences([original],path,'a'.repeat(64)),/SHA-256 mismatch/);
});
test('private recovery binds the original source URL and substantive provenance container',()=>{
 const original=withheld(),entry=recovery(original);
 for(const bad of [{source_url:'https://example.invalid/unrelated'},{provenance:{}},{provenance:[]},{provenance:'unverified statement'}])assert.throws(()=>replay.validatePrivateReferences([original],{references:[{...entry,...bad}]}),/provenance/);
});
test('archive groups separate API and pipeline even with identical model names',()=>{
 const rows=[{...scored('p',0.9),source:'api',model:'same-model',script:'greek',non_canonical:true},{...scored('p',0.5),source:'pipeline',model:'same-model',script:'greek',non_canonical:true}];
 const groups=replay.summarizeSourceModelGroups(rows);assert.equal(Object.keys(groups).length,2);
 const api=groups[JSON.stringify(['api','same-model'])],pipeline=groups[JSON.stringify(['pipeline','same-model'])];
 assert.equal(api.source,'api');assert.equal(pipeline.source,'pipeline');assert.equal(api.model,pipeline.model);assert.equal(api.all.rows,1);assert.equal(pipeline.all.rows,1);assert.equal(api.all.alignedRunMeanAccuracy,0.9);assert.equal(pipeline.all.alignedRunMeanAccuracy,0.5);
});
