#!/usr/bin/env node
// Export only credential-free immutable Debug-log snapshots; no provider/model calls.
import {readFileSync,readdirSync,openSync,readSync,closeSync,fstatSync,constants,mkdirSync,writeFileSync,existsSync} from 'node:fs';
import {resolve,isAbsolute,join} from 'node:path';import {pathToFileURL} from 'node:url';import {createHash} from 'node:crypto';import {isDeepStrictEqual} from 'node:util';
import {readExplicitTokenFile} from './run-lmstudio-budget-trace-auth.mjs';
const sha=bytes=>createHash('sha256').update(bytes).digest('hex');
export class LogBoundaryError extends Error{}
export function containsCredential(bytes,token){
 const match=token.match(/^sk-lm-([a-zA-Z0-9]{8}):([a-zA-Z0-9]{20})$/);if(!match)throw new LogBoundaryError('Explicit token admission failed');
 const secrets=[token,match[2]];const needles=secrets.flatMap(s=>[s,Buffer.from(s).toString('base64')]);
 const text=bytes.toString('utf8');const normalized=text.replace(/\\+u00([0-9a-f]{2})/gi,(_,hex)=>String.fromCharCode(parseInt(hex,16))).replace(/%([0-9a-f]{2})/gi,(_,hex)=>String.fromCharCode(parseInt(hex,16)));
 return needles.some(needle=>bytes.includes(Buffer.from(needle))||normalized.includes(needle));
}
function boundedLog(path,maximum=80_000_000){
 let fd;try{fd=openSync(path,constants.O_RDONLY|constants.O_NOFOLLOW|constants.O_NONBLOCK);const before=fstatSync(fd);if(!before.isFile()||before.size>maximum)throw new LogBoundaryError('Log input refused');const buffer=Buffer.alloc(before.size+1);let count=0;while(count<buffer.length){const n=readSync(fd,buffer,count,buffer.length-count,null);if(!n)break;count+=n;}const after=fstatSync(fd);if(count!==before.size||after.size!==before.size||after.mtimeMs!==before.mtimeMs||after.ctimeMs!==before.ctimeMs||after.ino!==before.ino)throw new LogBoundaryError('Log changed during scan');return buffer.subarray(0,count);}catch(error){if(error instanceof LogBoundaryError)throw error;throw new LogBoundaryError('Log input refused');}finally{if(fd!==undefined)closeSync(fd);}
}
export function selectLogPaths(directory,glob){
 if(!isAbsolute(directory)||typeof glob!=='string'||!glob||glob.includes('/')||glob.includes('\\'))throw new LogBoundaryError('Explicit local log selection required');
 const pattern=new RegExp('^'+glob.replace(/[.+^${}()|[\]\\]/g,'\\$&').replaceAll('*','.*').replaceAll('?','.')+'$');const names=readdirSync(directory).filter(name=>pattern.test(name));
 function order(name){const found=name.match(/^(.*)\.(\d+)\.log$/);return found?[found[1],Number(found[2])]:[name,-1];}
 names.sort((a,b)=>{const x=order(a),y=order(b);return x[0].localeCompare(y[0])||x[1]-y[1];});if(!names.length||names.length>100)throw new LogBoundaryError('Bounded nonempty log selection required');return names.map(name=>join(directory,name));
}
export function guardLogs({tokenFile,authAdmission,authAdmissionSha256,logsDir,logGlob,out}){
 if(!isAbsolute(out)||existsSync(out))throw new LogBoundaryError('Fresh export directory required');
 const admissionBytes=boundedLog(authAdmission,1_000_000);if(sha(admissionBytes)!==authAdmissionSha256)throw new LogBoundaryError('Authentication admission pin mismatch');const admission=JSON.parse(admissionBytes);
 if(admission.protocol!=='SL-MSS-BUDGET-AUTH-1'||admission.mode!=='explicit-owner-token-file'||admission.explicitFileAdmitted!==true||!admission.credentialFileIdentity)throw new LogBoundaryError('Explicit authentication admission required');
 let identity;const token=readExplicitTokenFile(tokenFile,value=>identity=value);if(!isDeepStrictEqual(identity,admission.credentialFileIdentity))throw new LogBoundaryError('Explicit credential file identity changed');
 const paths=selectLogPaths(logsDir,logGlob),captured=[];let total=0;
 try{
  for(const path of paths){if(containsCredential(Buffer.from(path),token))throw new LogBoundaryError('Credential echo refused');const bytes=boundedLog(path);total+=bytes.length;if(total>800_000_000){bytes.fill(0);throw new LogBoundaryError('Log total bound exceeded');}if(containsCredential(bytes,token)){bytes.fill(0);throw new LogBoundaryError('Credential echo refused');}captured.push({sourcePath:path,bytes});}
  // No directory or exported bytes exist until every selected input has passed.
  mkdirSync(out,{recursive:false,mode:0o700});const records=[];
  for(const [index,item]of captured.entries()){const name='safe-'+String(index).padStart(3,'0')+'.log';const target=join(out,name);writeFileSync(target,item.bytes,{flag:'wx',mode:0o600});records.push({path:target,sourcePath:item.sourcePath,bytes:item.bytes.length,sha256:sha(item.bytes)});}
  const result={protocol:'LMSTUDIO-AUTH-LOG-BOUNDARY-1',complete:true,scannedUtc:new Date().toISOString(),credentialSource:'explicit-owner-file',sameCredentialFileIdentityVerified:true,credentialValuePersisted:false,authAdmissionSha256,rawLogs:records,guardSourceSha256:sha(readFileSync(new URL(import.meta.url))),limitations:['Credential needles and encodings stay in process memory; no credential digest is retained.','Guard covers literal complete API token/passkey, Base64, percent and ASCII Unicode escapes; not arbitrary covert encodings.','All files are captured and checked before any export. Use these immutable safe snapshots for later extraction.','Credential-free does not mean content-redacted: logs may contain unrelated public/private model text.']};writeFileSync(join(out,'auth-log-boundary.json'),JSON.stringify(result,null,2)+'\n',{flag:'wx',mode:0o600});return result;
 }finally{for(const item of captured)item.bytes.fill(0);}
}
export function main(argv=process.argv.slice(2)){
 const args={};for(let i=0;i<argv.length;i++){const key=argv[i],value=argv[++i];const map={'--token-file':'tokenFile','--auth-admission':'authAdmission','--auth-admission-sha256':'authAdmissionSha256','--logs-dir':'logsDir','--log-glob':'logGlob','--out':'out'};if(!map[key]||!value)throw new LogBoundaryError('Explicit bounded inputs required');args[map[key]]=value;}
 if(!args.tokenFile||!args.authAdmission||!/^[a-f0-9]{64}$/.test(args.authAdmissionSha256??'')||!args.logsDir||!args.logGlob||!args.out)throw new LogBoundaryError('Explicit bounded inputs required');
 args.authAdmission=resolve(args.authAdmission);args.logsDir=resolve(args.logsDir);args.out=resolve(args.out);const result=guardLogs(args);console.log(JSON.stringify({complete:true,files:result.rawLogs.length,credentialValuePersisted:false}));return 0;
}
if(process.argv[1]&&import.meta.url===pathToFileURL(resolve(process.argv[1])).href){try{process.exitCode=main();}catch{console.error('AUTH_LOG_EXPORT_REFUSED');process.exitCode=1;}}
