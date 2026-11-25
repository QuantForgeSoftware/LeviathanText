/** Isolated counterpart of the frozen binary fingerprint specification. No API or store writes. */
import {createHash} from 'node:crypto';
export interface ExpectedOwnerV1 { workspaceNamespace: string; accountId: string; }
export interface AppendOperationV1 {
  formatVersion: 1; expectedOwner: ExpectedOwnerV1; operationId: string; projectId: string;
  lineId: string; layer: 'L1Diplomatic' | 'L2Editorial'; text: string;
  requestedParentRevisionId: string | null; merge: boolean;
}
export class FingerprintRefusal extends Error {
  readonly code: string;
  constructor(code: string) { super('The bounded fingerprint contract refused this input.'); this.code=code; }
}
const refuse=(code: string): never=>{throw new FingerprintRefusal(code);};
const encoder=new TextEncoder();
const uuid=(x: unknown): x is string=>typeof x==='string' && /^[a-f0-9]{8}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{12}$/.test(x) && x!=='00000000-0000-0000-0000-000000000000';
function record(value: unknown,keys: readonly string[]): Record<string,unknown> {
  if(!value || typeof value!=='object' || Array.isArray(value))return refuse('InvalidRequest');
  const prototype=Object.getPrototypeOf(value);if(prototype!==Object.prototype&&prototype!==null)return refuse('InvalidRequest');
  const actual=Reflect.ownKeys(value);if(actual.length!==keys.length||actual.some(k=>typeof k!=='string'||!keys.includes(k)))return refuse('InvalidRequest');
  for(const key of keys){const descriptor=Object.getOwnPropertyDescriptor(value,key);if(!descriptor||!('value'in descriptor))return refuse('InvalidRequest');}
  return value as Record<string,unknown>;
}
function entity(value: unknown,prefix: string): value is string {
  return typeof value==='string'&&value.startsWith(prefix+'-')&&/^[A-Za-z0-9_.:-]{1,63}$/.test(value.slice(prefix.length+1));
}
export function strictTextBytes(text: unknown): Uint8Array {
  if(typeof text!=='string'||text.length>65_536)return refuse('TextBounds');
  let scalars=0;
  for(let i=0;i<text.length;i++,scalars++){
    const c=text.charCodeAt(i);
    if(c>=0xd800&&c<=0xdbff){const next=text.charCodeAt(++i);if(!(next>=0xdc00&&next<=0xdfff))return refuse('InvalidScalar');}
    else if(c>=0xdc00&&c<=0xdfff)return refuse('InvalidScalar');
  }
  if(scalars>32_768)return refuse('TextBounds');
  const bytes=encoder.encode(text);if(bytes.length>65_536)return refuse('TextBounds');return bytes;
}
export function validateRequest(value: unknown): asserts value is AppendOperationV1 {
  const r=record(value,['formatVersion','expectedOwner','operationId','projectId','lineId','layer','text','requestedParentRevisionId','merge']);
  const owner=record(r['expectedOwner'],['workspaceNamespace','accountId']);
  if(!uuid(owner['workspaceNamespace'])||typeof owner['accountId']!=='string'||!/^[A-Za-z0-9_.:-]{1,128}$/.test(owner['accountId'])||owner['accountId']==='usr-local'||owner['accountId']==='usr-bootstrap')return refuse('InvalidOwner');
  if(r['formatVersion']!==1||!uuid(r['operationId'])||!entity(r['projectId'],'col')||!entity(r['lineId'],'ln')
    ||(r['layer']!=='L1Diplomatic'&&r['layer']!=='L2Editorial')||typeof r['merge']!=='boolean'
    ||(r['requestedParentRevisionId']!==null&&!entity(r['requestedParentRevisionId'],'rev')))return refuse('InvalidRequest');
  strictTextBytes(r['text']);
}
export function fingerprintBytes(value: unknown): Uint8Array {
  validateRequest(value);const parts: Uint8Array[]=[encoder.encode('LT-AUTH-REVISION-1\0')];
  const lp=(text: string)=>{const bytes=encoder.encode(text),length=new Uint8Array(4);new DataView(length.buffer).setUint32(0,bytes.length,false);parts.push(length,bytes);};
  for(const text of[value.expectedOwner.workspaceNamespace,value.expectedOwner.accountId,value.operationId,value.projectId,value.lineId])lp(text);
  parts.push(Uint8Array.of(value.layer==='L1Diplomatic'?1:2));
  parts.push(Uint8Array.of(value.requestedParentRevisionId===null?0:1));if(value.requestedParentRevisionId!==null)lp(value.requestedParentRevisionId);
  parts.push(Uint8Array.of(value.merge?1:0));lp(value.text);
  const size=parts.reduce((n,x)=>n+x.length,0);if(size>70_000)return refuse('EncodingBounds');
  const result=new Uint8Array(size);let offset=0;for(const part of parts){result.set(part,offset);offset+=part.length;}return result;
}
export function fingerprint(value: unknown): string { return createHash('sha256').update(fingerprintBytes(value)).digest('hex'); }
