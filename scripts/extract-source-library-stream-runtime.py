#!/usr/bin/env python3
"""Offline SL-MSS-BUDGET-STREAM-1 audit. No credentials, providers or training.

A negative study retains all twelve outcomes. Partial image/framing observations never
replace known client completion or satisfy the complete-study intervention gate.
"""
from __future__ import annotations

import argparse
import base64
import codecs
from collections import Counter
import datetime as dt
import hashlib
import importlib.util
import io
import json
import math
from pathlib import Path
import re
import stat
from zoneinfo import ZoneInfo

PROTOCOL = 'SL-MSS-BUDGET-STREAM-RUNTIME-1'
STUDY = 'SL-MSS-BUDGET-STREAM-1'
MAX_JSON = 128_000_000
MAX_STREAM = 10_000_000
MAX_FRAME = 1_000_000
MAX_IMAGE = 40_000_000
MAX_LOG = 80_000_000
SEALED_COHORT = 'ba7f9f830aa376b2e5376a3f89987fc12b9d22fcf06d25325416b1c2deac1ed5'
CONFIG_SHA = '80dda523ec4c0b074e86f1456444ca5aca989aea6599b2af2939ba9b91388e0b'
SOURCE_PINS = {
    'run-lmstudio-budget-stream.mjs': 'ffe06391ee55ecd23bd821731a25ae186dcbc770e51b8fcf2a178f8f398744e0',
    'run-lmstudio-budget-stream-base.mjs': 'f2a4630072a104f5adc62d82094f1cfcafcd176daba18448c328898542451588',
    'run-lmstudio-budget-stream-auth.mjs': '6d2e270f9800d52541159922f1a1a1059c1ec859cfc5010f14349c251913bfb6',
    'guard-lmstudio-auth-logs.mjs': '3fc52deedccec448a47353e3e565ee0ea3d87b5b56075d20378d49c70d60f0ff',
    'extract-source-library-budget-runtime-v2.py': 'a53c24078ab8bb54e3ab5c144aa3e5ca36df3e55d05df3b55cfdf47f06827a8d',
    'extract-lmstudio-load-metadata-v2.py': '562a8bf37f7887ba6458f1aed318c3760931d8250e025fb39115db898cc8ef94',
    'extract-source-library-prompt-runtime.py': 'a84b598114848fa808aa573b7882e2ba7072100e62bdd5488eedcb06d66ebedb',
}
STREAM_SHA = SOURCE_PINS['run-lmstudio-budget-stream.mjs']
BASE_SHA = SOURCE_PINS['run-lmstudio-budget-stream-base.mjs']
AUTH_SHA = SOURCE_PINS['run-lmstudio-budget-stream-auth.mjs']
ORDER = ['greek-iliad-1', 'greek-iliad-13-idomeneus', 'blank-uniform', 'blank-textured',
         'greek-hero-pneumatica-178', 'greek-simplicius-in-phys-150']
PROMPT = 'Transcribe ALL text visible in this image using the appropriate Unicode script. Output ONLY the raw text. No commentary, no translation, no labels, no markdown.'


class AuditError(ValueError):
    """Fixed diagnostic codes only; never echo arbitrary input/provider text."""


def require(condition, code):
    if not condition:
        raise AuditError(code)


def digest(path, maximum=MAX_JSON):
    path = Path(path)
    try:
        info = path.lstat()
        require(stat.S_ISREG(info.st_mode) and info.st_size <= maximum, 'BOUNDED_REGULAR_INPUT_REQUIRED')
        result = hashlib.sha256()
        with path.open('rb') as stream:
            for chunk in iter(lambda: stream.read(1_048_576), b''):
                result.update(chunk)
        return result.hexdigest()
    except OSError as error:
        raise AuditError('INPUT_UNAVAILABLE') from error


def hex_sha(value):
    return isinstance(value, str) and re.fullmatch('[a-f0-9]{64}', value) is not None


def strict_json(value):
    def pairs(items):
        result = {}
        for key, entry in items:
            require(key not in result, 'DUPLICATE_JSON_KEY')
            result[key] = entry
        return result
    def constant(_):
        raise AuditError('NONFINITE_JSON_NUMBER')
    try:
        if isinstance(value, (bytes, bytearray)):
            value = bytes(value).decode('utf-8', errors='strict')
        require(isinstance(value, str) and not value.startswith('\ufeff'), 'UTF8_JSON_WITHOUT_BOM_REQUIRED')
        return json.loads(value, object_pairs_hook=pairs, parse_constant=constant)
    except (UnicodeError, json.JSONDecodeError) as error:
        raise AuditError('INVALID_UTF8_JSON') from error


def module(name, filename):
    path = Path(__file__).with_name(filename)
    require(digest(path) == SOURCE_PINS[filename], 'QUALIFIED_HELPER_CHANGED')
    spec = importlib.util.spec_from_file_location(name, path)
    value = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(value)
    return value


budget = module('stream_budget_pure', 'extract-source-library-budget-runtime-v2.py')
wire, load = budget.wire, budget.load


def utf16_length(text):
    return len(text.encode('utf-16-le', errors='surrogatepass')) // 2


def finite(value):
    return type(value) in (int, float) and math.isfinite(value) and value >= 0


def replay_sse(raw, *, require_terminal=True):
    """Independent bounded replay; no fabricated receive timestamps or transport end."""
    require(isinstance(raw, bytes) and len(raw) <= MAX_STREAM, 'SSE_BYTE_BOUND')
    try:
        decoder = codecs.getincrementaldecoder('utf-8')(errors='strict')
        text = decoder.decode(raw, final=require_terminal)
        utf8_tail = len(decoder.getstate()[0])
    except UnicodeError as error:
        raise AuditError('SSE_INVALID_UTF8') from error
    data, content, reasoning = [], [], []
    frame_bytes = events = content_count = reasoning_count = 0
    identity = {'id': None, 'model': None}
    usage = finish = None
    done = False
    incomplete_tail = False
    for line in io.StringIO(text):
        # SSE uses only LF/CRLF; Unicode line separators are ordinary data.
        frame_bytes += len(line.encode('utf-8'))
        require(frame_bytes <= MAX_FRAME, 'SSE_FRAME_BOUND')
        if not line.endswith('\n'):
            require(not require_terminal, 'SSE_UNTERMINATED_FRAME')
            incomplete_tail = True
            break
        line = line[:-1]
        if line.endswith('\r'):
            line = line[:-1]
        if line:
            if line.startswith(':'):
                continue
            key, separator, value = line.partition(':')
            if not separator:
                value = ''
            if value.startswith(' '):
                value = value[1:]
            if key == 'data':
                data.append(value)
            else:
                require(key in ('event', 'id', 'retry'), 'SSE_UNSUPPORTED_FIELD')
            continue
        frame_bytes = 0
        if not data:
            continue
        body = '\n'.join(data)
        data = []
        require(not done, 'SSE_EVENT_AFTER_DONE')
        events += 1
        if body == '[DONE]':
            require(finish is not None, 'SSE_DONE_BEFORE_FINISH')
            done = True
            continue
        value = strict_json(body)
        require(isinstance(value, dict) and not value.get('error'), 'SSE_INVALID_EVENT')
        for key in ('id', 'model'):
            if key not in value:
                continue
            supplied = value[key]
            require(isinstance(supplied, str) and bool(supplied) and utf16_length(supplied) <= 1024,
                    'SSE_INVALID_IDENTITY')
            require(identity[key] is None or identity[key] == supplied, 'SSE_IDENTITY_DRIFT')
            identity[key] = supplied
        if value.get('usage') is not None:
            require(usage is None and isinstance(value['usage'], dict), 'SSE_INVALID_USAGE')
            usage = value['usage']
            require(all(type(usage.get(k)) is int and 0 <= usage[k] <= 2**53 - 1
                        for k in ('prompt_tokens', 'completion_tokens', 'total_tokens')), 'SSE_INVALID_USAGE')
        choices = value.get('choices')
        require(isinstance(choices, list), 'SSE_INVALID_CHOICES')
        if not choices:
            require(value.get('usage') is not None, 'SSE_EMPTY_CHOICES')
            continue
        require(len(choices) == 1, 'SSE_MULTIPLE_CHOICES')
        choice = choices[0]
        require(isinstance(choice, dict) and type(choice.get('index')) is int and choice['index'] == 0,
                'SSE_INVALID_CHOICE_INDEX')
        delta = choice.get('delta')
        require(isinstance(delta, dict) and set(delta) <= {'role', 'content', 'reasoning_content'},
                'SSE_UNSUPPORTED_DELTA')
        require('role' not in delta or delta['role'] == 'assistant', 'SSE_INVALID_ROLE')
        for key in ('content', 'reasoning_content'):
            require(delta.get(key) is None or isinstance(delta[key], str), 'SSE_INVALID_TEXT_DELTA')
        addition, thought = delta.get('content') or '', delta.get('reasoning_content') or ''
        require(finish is None or not (addition or thought or choice.get('finish_reason') is not None),
                'SSE_CONTENT_AFTER_FINISH')
        if addition:
            content.append(addition)
            content_count += 1
        if thought:
            reasoning.append(thought)
            reasoning_count += 1
        if choice.get('finish_reason') is not None:
            require(isinstance(choice['finish_reason'], str) and bool(choice['finish_reason']), 'SSE_INVALID_FINISH')
            finish = choice['finish_reason']
    require(frame_bytes + utf8_tail <= MAX_FRAME, 'SSE_FRAME_BOUND')
    if require_terminal:
        require(not data and frame_bytes == 0 and not utf8_tail, 'SSE_UNTERMINATED_FRAME')
        require(done and finish is not None, 'SSE_MISSING_TERMINAL')
    return {**identity, 'content': ''.join(content), 'reasoning': ''.join(reasoning), 'usage': usage,
            'finishReason': finish, 'doneReceived': done, 'eventCount': events,
            'terminalFramesPresent': done and finish is not None and not (data or frame_bytes or utf8_tail or incomplete_tail),
            'incompleteTailPresent': bool(data or frame_bytes or utf8_tail or incomplete_tail),
            'contentDeltaCount': content_count, 'reasoningDeltaCount': reasoning_count}


class Inputs:
    def __init__(self):
        self.pins = {}

    def pin(self, path, expected=None, maximum=MAX_JSON):
        path = Path(path).absolute()
        actual = digest(path, maximum)
        require(expected is None or hex_sha(expected) and actual == expected, 'INPUT_CHECKSUM_MISMATCH')
        if str(path) in self.pins:
            require(self.pins[str(path)]['sha256'] == actual, 'INPUT_CHANGED_DURING_AUDIT')
        info = {'path': str(path), 'sha256': actual, 'bytes': path.stat().st_size, 'maximumBytes': maximum}
        self.pins[str(path)] = info
        return info

    def bytes(self, path, expected=None, maximum=MAX_JSON):
        info = self.pin(path, expected, maximum)
        data = Path(path).read_bytes()
        require(len(data) == info['bytes'] and hashlib.sha256(data).hexdigest() == info['sha256'],
                'INPUT_CHANGED_DURING_READ')
        return data

    def json(self, path, expected=None, maximum=MAX_JSON):
        return strict_json(self.bytes(path, expected, maximum))

    def close(self):
        for info in self.pins.values():
            require(digest(info['path'], info['maximumBytes']) == info['sha256'], 'INPUT_CHANGED_DURING_AUDIT')


def expected_load(cap):
    return {'contextLength': 32768, 'maxParallelPredictions': 1, 'gpu': {'ratio': 'max'},
            'llamaCppArgumentsOverride': {'enabled': True, 'disabledParameters': ['--image-max-tokens'],
                'overrideParameters': [{'key': '--image-max-tokens', 'value': str(cap)}], 'excludeAllConfig': False}}


def validate_identities(plan, rows, cohort, config, cohort_sha, config_sha):
    require(plan.get('protocol') == STUDY and plan.get('stage') == 'budget-stream-diagnostic', 'WRONG_STREAM_STUDY')
    require(plan.get('plannedRequests') == 12 and plan.get('maximumCampaignRequests') == 12
            and isinstance(plan.get('slots'), list) and len(plan['slots']) == 12
            and isinstance(rows, list) and len(rows) == 12, 'TWELVE_SLOT_DENOMINATOR_REQUIRED')
    require(cohort.get('protocol') == 'SL-MSS-FRAME-1' and isinstance(cohort.get('stimuli'), list)
            and len(cohort['stimuli']) == 12, 'SEALED_COHORT_REQUIRED')
    require(plan.get('cohortSha256') == config.get('cohortSha256') == cohort_sha
            and plan.get('configSha256') == config_sha, 'CONFIG_COHORT_BINDING')
    require(plan.get('prompt') == PROMPT and plan.get('promptSha256') == hashlib.sha256(PROMPT.encode()).hexdigest(),
            'ORIGINAL_PROMPT_BINDING')
    required = {'contextLength': 32768, 'maxParallelPredictions': 1, 'temperature': 0, 'topP': 1,
                'seed': 42, 'maxOutputTokens': 16000, 'requestDeadlineSeconds': 600,
                'cleanupReserveSeconds': 120, 'wholeCampaignMaximumSeconds': 9000, 'stream': True}
    require(all(type(plan.get(k)) is type(v) and plan.get(k) == v for k, v in required.items()), 'REGISTERED_SETTINGS')
    require(plan.get('sourceOrderEachArm') == ORDER and plan.get('runnerSha256') == BASE_SHA
            and plan.get('streamRunnerSourceSha256') == STREAM_SHA, 'STREAM_SOURCE_ORDER_PIN')
    auth = plan.get('authentication', {})
    require(auth.get('mode') == 'explicit-owner-token-file' and auth.get('credentialRead') is True
            and auth.get('ambientCredentialLookup') is False and auth.get('wrapperSourceSha256') == AUTH_SHA
            and auth.get('originalDriverSha256') == BASE_SHA, 'EXPLICIT_AUTH_PLAN_REQUIRED')
    for key, config_key in [('modelPath', 'modelPath'), ('projectorPath', 'projectorPath'), ('modelSha256', 'modelSha256'),
                            ('projectorSha256', 'projectorSha256'), ('sdkTreeSha256', 'sdkTreeSha256'),
                            ('lmsExecutableSha256', 'lmsSha256')]:
        require(plan.get(key) == config.get(config_key), 'CONFIG_INPUT_BINDING')
    start, end = wire.aware(plan.get('campaignStartedUtc')), wire.aware(plan.get('campaignDeadlineUtc'))
    require(120 < (end - start).total_seconds() <= 9000, 'CAMPAIGN_DEADLINE')
    ids = plan.get('identifiers')
    require(isinstance(ids, dict) and set(ids) == {'4096', '8192'}
            and len(set(ids.values())) == 2 and all(isinstance(v, str) and v.strip() and utf16_length(v) <= 1024 for v in ids.values()),
            'TWO_OWNED_IDENTIFIERS_REQUIRED')
    require(plan.get('loadConfigs') == {str(cap): expected_load(cap) for cap in (4096, 8192)}, 'LOAD_REQUEST_CONFIG')
    selected = {}
    require(len({s.get('id') for s in cohort['stimuli']}) == 12, 'DUPLICATE_STIMULUS')
    for source in ORDER:
        found = [s for s in cohort['stimuli'] if s.get('sourceSlug') == source and s.get('condition') == 'full']
        require(len(found) == 1, 'UNIQUE_FULL_FRAME_REQUIRED')
        selected[source] = found[0]
    for i, (slot, row) in enumerate(zip(plan['slots'], rows)):
        cap = 4096 if i < 6 else 8192
        source = ORDER[i % 6]
        item = selected[source]
        expected = {'slot': i, 'stimulusId': item['id'], 'sourceSlug': source, 'condition': 'full', 'role': item['role'],
                    'blankFamily': item['blankFamily'], 'mime': item['mime'], 'stage': 'budget-stream-diagnostic',
                    'imageTokenBudget': cap, 'modelIdentifier': ids[str(cap)]}
        require(all(type(slot.get(k)) is type(v) and slot.get(k) == v
                    and type(row.get(k)) is type(v) and row.get(k) == v for k, v in expected.items()), 'SLOT_ORDER_IDENTITY')
        require(row.get('status') in {'NotAttempted', 'InFlight', 'Completed', 'Failed', 'Truncated', 'InvalidFinishReason'},
                'UNKNOWN_OUTCOME_STATUS')
    return selected


def guarded_logs(inputs, guardpath, guardsha, admissionpath, closed_after):
    guard = inputs.json(guardpath, guardsha, 1_000_000)
    admission = inputs.json(admissionpath, maximum=1_000_000)
    require(guard.get('protocol') == 'LMSTUDIO-AUTH-LOG-BOUNDARY-1' and guard.get('complete') is True
            and guard.get('sameCredentialFileIdentityVerified') is True and guard.get('credentialValuePersisted') is False
            and guard.get('guardSourceSha256') == SOURCE_PINS['guard-lmstudio-auth-logs.mjs'], 'GUARDED_LOG_BOUNDARY_REQUIRED')
    require(guard.get('authAdmissionSha256') == digest(admissionpath), 'GUARD_AUTH_ADMISSION_BINDING')
    require(admission.get('protocol') == 'SL-MSS-BUDGET-AUTH-1' and admission.get('mode') == 'explicit-owner-token-file'
            and admission.get('explicitFileAdmitted') is True and admission.get('ambientCredentialLookup') is False
            and isinstance(admission.get('credentialFileIdentity'), dict)
            and admission.get('wrapperSourceSha256') == AUTH_SHA and admission.get('originalDriverSha256') == BASE_SHA
            and admission.get('sdkEndpoint') == 'ws://127.0.0.1:1234'
            and admission.get('httpEndpoint') == 'http://127.0.0.1:1234/v1/chat/completions', 'EXPLICIT_AUTH_ADMISSION')
    require(wire.aware(guard.get('scannedUtc')) >= closed_after, 'GUARD_PRECEDES_TRANSPORT_SETTLEMENT')
    logs = guard.get('rawLogs')
    require(isinstance(logs, list) and 0 < len(logs) <= 100, 'GUARD_LOG_SET_BOUND')
    total, paths, seen = 0, [], set()
    for i, entry in enumerate(logs):
        path = Path(entry.get('path', ''))
        require(path.is_absolute() and path.parent.resolve() == Path(guardpath).parent.resolve()
                and path.name == f'safe-{i:03d}.log' and str(path) not in seen, 'IMMUTABLE_SAFE_LOG_PATH_REQUIRED')
        require(type(entry.get('bytes')) is int and 0 <= entry['bytes'] <= MAX_LOG, 'GUARD_LOG_SIZE')
        inputs.pin(path, entry.get('sha256'), MAX_LOG)
        require(path.stat().st_size == entry['bytes'], 'GUARD_LOG_SIZE')
        total += entry['bytes']
        require(total <= 800_000_000, 'GUARD_TOTAL_LOG_BOUND')
        seen.add(str(path)); paths.append(path)
    return paths, admission


def completion_boundary(inputs, run, plan, rows):
    summary = inputs.json(run / 'summary.json')
    stream_summary = inputs.json(run / 'stream-summary.json')
    auth = inputs.json(run / 'auth-completion.json')
    stream = inputs.json(run / 'stream-completion.json')
    diagnostic = inputs.json(run / 'auth-diagnostic.json')
    closure = inputs.json(run / 'input-closure.json')
    admission = inputs.json(run / 'auth-admission.json')
    cleanup = inputs.json(run / 'cleanup.json')
    counts = dict(Counter(r['status'] for r in rows))
    require(summary.get('protocol') == 'SL-MSS-BUDGET-TRACE-1' and summary.get('execute') is True
            and summary.get('plannedRequests') == 12 and summary.get('statusCounts') == counts
            and summary.get('authenticationMode') == 'explicit-owner-token-file'
            and summary.get('authWrapperSourceSha256') == AUTH_SHA, 'PARENT_SUMMARY_IDENTITY')
    require(auth.get('protocol') == 'SL-MSS-BUDGET-AUTH-COMPLETION-1' and auth.get('authenticatedRun') is True
            and auth.get('wrapperSourceSha256') == AUTH_SHA and auth.get('originalDriverSha256') == BASE_SHA
            and auth.get('summaryReceiptWritten') is True and auth.get('diagnosticReceiptWritten') is True
            and auth.get('summarySha256') == digest(run / 'summary.json')
            and auth.get('authDiagnosticSha256') == digest(run / 'auth-diagnostic.json')
            and auth.get('authAdmissionSha256') == digest(run / 'auth-admission.json'), 'PARENT_AUTH_COMPLETION_BINDING')
    require(admission.get('configSha256') == plan['configSha256'], 'AUTH_CONFIG_BINDING')
    require(stream.get('protocol') == 'SL-MSS-BUDGET-STREAM-COMPLETION-1' and stream.get('authenticatedRun') is True
            and stream.get('streamRunnerSourceSha256') == STREAM_SHA and stream.get('baseSourceSha256') == BASE_SHA
            and stream.get('authSourceSha256') == AUTH_SHA, 'STREAM_COMPLETION_IDENTITY')
    for key, filename in [('streamSummarySha256', 'stream-summary.json'), ('authCompletionSha256', 'auth-completion.json'),
                          ('planSha256', 'plan.json'), ('attemptsSha256', 'attempts.json'),
                          ('inputClosureSha256', 'input-closure.json'), ('authAdmissionSha256', 'auth-admission.json')]:
        require(stream.get(key) == digest(run / filename), 'STREAM_COMPLETION_BINDING')
    require(stream_summary.get('protocol') == STUDY and stream_summary.get('execute') is True
            and stream_summary.get('baseLifecycleProtocol') == 'SL-MSS-BUDGET-TRACE-1'
            and stream_summary.get('streamRunnerSourceSha256') == STREAM_SHA
            and stream_summary.get('stream') is True and stream_summary.get('streamCompletionRequired') is True
            and stream_summary.get('requestDeadlineSeconds') == 600 and stream_summary.get('plannedRequests') == 12
            and stream_summary.get('statusCounts') == counts, 'STREAM_SUMMARY_IDENTITY')
    unknown = any(r.get('requestSettlementKnown') is False for r in rows)
    require(stream_summary.get('pendingRequestUnknown') is unknown, 'REQUEST_SETTLEMENT_SUMMARY')
    require(isinstance(summary.get('receiptErrors'), list) and isinstance(stream_summary.get('receiptErrors'), list)
            and isinstance(stream.get('receiptErrors'), list), 'RECEIPT_ERROR_ACCOUNTING')
    all_normal = all(r['status'] == 'Completed' and r.get('streamComplete') is True
                     and r.get('responseIdentityVerified') is True and r.get('requestSettlementKnown') is True for r in rows)
    require(type(summary.get('success')) is bool and type(auth.get('success')) is bool
            and type(stream_summary.get('success')) is bool and type(stream.get('success')) is bool, 'COMPLETION_SUCCESS_TYPE')
    require(not auth['success'] or summary['success'], 'AUTH_SUCCESS_WITHOUT_PARENT')
    require(stream_summary['success'] == (summary['success'] and all_normal)
            and stream['success'] == (stream_summary['success'] and not stream['receiptErrors']), 'STREAM_SUCCESS_CONJUNCTION')
    require(not summary['success'] or (all_normal and summary['receiptErrors'] == []), 'PARENT_FALSE_SUCCESS')
    require(not auth['success'] or diagnostic is None, 'POSITIVE_AUTH_DIAGNOSTIC')
    required_closure = {'cohortSha256': plan['cohortSha256'], 'modelSha256': plan['modelSha256'],
        'projectorSha256': plan['projectorSha256'], 'sdkTreeSha256': plan['sdkTreeSha256'],
        'lmsExecutableSha256': plan['lmsExecutableSha256'], 'originalDriverSha256': BASE_SHA,
        'authWrapperSourceSha256': AUTH_SHA, 'streamRunnerSourceSha256': STREAM_SHA}
    closure_ok = closure.get('verified') is True and all(closure.get(k) == v for k, v in required_closure.items())
    require(summary.get('inputClosureVerified') is closure_ok and stream_summary.get('inputClosureVerified') is closure_ok,
            'CLOSURE_SUMMARY_BINDING')
    ids = set(plan['identifiers'].values())
    cleanup_ok = (isinstance(cleanup, list) and len(cleanup) == 2
        and {r.get('identifier') for r in cleanup} == ids
        and all(r.get('verified') is True and r.get('ownedAbsent') is True and r.get('sdkOwnedAbsent') is True
                and r.get('loadSettlementKnown') is True
                and (r.get('sdkUnloadSucceeded') is True or r.get('nativeFallbackSucceeded') is True) for r in cleanup))
    require(summary.get('cleanup') == cleanup and stream_summary.get('cleanup') == cleanup, 'CLEANUP_SUMMARY_BINDING')
    pending = any(r.get('loadSettlementKnown') is False for r in cleanup)
    require(summary.get('pendingLoadUnknown') is pending and stream_summary.get('pendingLoadUnknown') is pending,
            'LOAD_SETTLEMENT_SUMMARY')
    positive = (summary['success'] and auth['success'] and stream_summary['success'] and stream['success']
                and all_normal and not unknown and not pending
                and summary['receiptErrors'] == stream_summary['receiptErrors'] == stream['receiptErrors'] == [])
    return {'verified': True, 'positive': positive, 'cleanup': cleanup_ok, 'closure': closure_ok,
            'knownRequestSettlement': not unknown, 'knownLoadSettlement': not pending}


def validate_request(inputs, run, row, item, plan):
    slot = row['slot']; prefix = f'{slot:03d}'
    raw = inputs.bytes(run / 'requests' / (prefix + '.json'), row.get('requestSha256'))
    body = strict_json(raw)
    require(set(body) == {'model', 'messages', 'temperature', 'top_p', 'seed', 'max_tokens', 'stream'}, 'REQUEST_FIELDS')
    require(body.get('model') == row['modelIdentifier'] and body.get('stream') is True
            and type(body.get('seed')) is int and body['seed'] == 42
            and type(body.get('max_tokens')) is int and body['max_tokens'] == 16000, 'REQUEST_MODEL_DECODING')
    require(all(type(body.get(k)) in (int, float) and body[k] == v for k, v in [('temperature', 0), ('top_p', 1)]),
            'REQUEST_SAMPLING')
    messages = body.get('messages')
    require(isinstance(messages, list) and len(messages) == 1 and isinstance(messages[0], dict)
            and set(messages[0]) == {'role', 'content'} and messages[0].get('role') == 'user', 'REQUEST_MESSAGES')
    content = messages[0].get('content')
    require(isinstance(content, list) and len(content) == 2 and content[0] == {'type': 'text', 'text': PROMPT}, 'REQUEST_PROMPT')
    media = content[1]
    require(isinstance(media, dict) and set(media) == {'type', 'image_url'} and media.get('type') == 'image_url'
            and isinstance(media.get('image_url'), dict) and set(media['image_url']) == {'url'}, 'REQUEST_IMAGE_SHAPE')
    uri = media['image_url']['url']; header = 'data:' + item['mime'] + ';base64,'
    require(isinstance(uri, str) and uri.startswith(header) and len(uri) <= 4 * MAX_IMAGE // 3 + 100, 'REQUEST_IMAGE_BOUND')
    try:
        image = base64.b64decode(uri[len(header):], validate=True)
    except (ValueError, base64.binascii.Error) as error:
        raise AuditError('REQUEST_IMAGE_BASE64') from error
    require(len(image) <= MAX_IMAGE and hashlib.sha256(image).hexdigest() == row.get('imageSha256') == item['sha256'],
            'REQUEST_IMAGE_HASH')
    require(type(row.get('requestDeadlineSeconds')) is int and row['requestDeadlineSeconds'] == 600, 'REQUEST_DEADLINE')
    require(finite(row.get('elapsedSeconds')) and row['elapsedSeconds'] <= 611, 'REQUEST_ELAPSED_BOUND')
    start = wire.aware(row['startedUtc'])
    require(start >= wire.aware(plan['campaignStartedUtc'])
            and start + dt.timedelta(seconds=720) <= wire.aware(plan['campaignDeadlineUtc']), 'REQUEST_CAMPAIGN_ADMISSION')
    return True


def validate_timing(row, side, replay):
    require(side.get('protocol') == 'LMSTUDIO-CLIENT-SSE-1' and side.get('transportSettled') is True
            and type(side.get('complete')) is bool and type(side.get('sourceTransportComplete')) is bool
            and side.get('clientRSSOnly') is True and type(side.get('sampledClientRSSMaxBytes')) is int
            and side['sampledClientRSSMaxBytes'] > 0, 'STREAM_TIMING_IDENTITY')
    settled = side.get('transportSettledMs')
    require(finite(settled) and settled <= 611_000, 'STREAM_SETTLEMENT_BOUND')
    start = wire.aware(side.get('transportStartedUtc')); end = wire.aware(side.get('transportSettledUtc'))
    row_start = wire.aware(row['startedUtc'])
    require(start >= row_start and end >= start and end <= row_start + dt.timedelta(seconds=row['elapsedSeconds'] + 1)
            and abs((end - start).total_seconds() * 1000 - settled) <= 1000, 'STREAM_WALL_CLOCK_BINDING')
    for key in ['headersReceivedMs', 'firstByteReceivedMs', 'firstDataEventMs', 'firstContentDeltaMs',
                'lastContentDeltaMs', 'finishReceivedMs', 'doneReceivedMs', 'httpEndedMs']:
        require(side.get(key) is None or finite(side[key]) and side[key] <= settled, 'STREAM_TIMING_ORDER')
    order = [side.get(k) for k in ['headersReceivedMs', 'firstByteReceivedMs', 'firstDataEventMs',
             'firstContentDeltaMs', 'lastContentDeltaMs', 'finishReceivedMs', 'doneReceivedMs', 'httpEndedMs']]
    observed = [v for v in order if v is not None]
    require(observed == sorted(observed) and finite(side.get('largestContentGapMs'))
            and side['largestContentGapMs'] <= settled, 'STREAM_TIMING_ORDER')
    if replay is not None:
        for key in ['id', 'model', 'finishReason', 'doneReceived', 'eventCount', 'contentDeltaCount', 'reasoningDeltaCount', 'usage']:
            require(side.get(key) == replay[key], 'SSE_SIDECAR_RECONSTRUCTION')
        require(side.get('partialText') == replay['content'] and side.get('partialReasoning') == replay['reasoning']
                and side.get('contentUTF16CodeUnits') == utf16_length(replay['content'])
                and side.get('reasoningUTF16CodeUnits') == utf16_length(replay['reasoning']), 'SSE_SIDECAR_TEXT_BINDING')
        require((side.get('firstContentDeltaMs') is not None) == (replay['contentDeltaCount'] > 0)
                and (side.get('lastContentDeltaMs') is not None) == (replay['contentDeltaCount'] > 0), 'STREAM_CONTENT_TIMING')
    return {k: side.get(k) for k in ['headersReceivedMs', 'firstByteReceivedMs', 'firstDataEventMs', 'firstContentDeltaMs',
            'lastContentDeltaMs', 'finishReceivedMs', 'doneReceivedMs', 'httpEndedMs', 'transportSettledMs',
            'eventCount', 'contentDeltaCount', 'reasoningDeltaCount', 'sampledClientRSSMaxBytes']}


def validate_stream(inputs, run, row):
    prefix = f"{row['slot']:03d}"
    side = inputs.json(run / 'streams' / (prefix + '.json'), maximum=MAX_STREAM)
    require(isinstance(row.get('streamTimings'), dict), 'LEDGER_STREAM_TIMINGS_MISSING')
    require({k: v for k, v in side.items() if k not in ('partialText', 'partialReasoning', 'partialOutputOnly')}
            == row['streamTimings'], 'LEDGER_SIDECAR_BINDING')
    require(row.get('streamComplete') is side.get('complete')
            and row.get('outerGateRefused') is side.get('outerGateRefused')
            and row.get('responseIdentityVerified') is side.get('responseIdentityVerified')
            and row.get('responseIdentityCode') == side.get('responseIdentityCode')
            and row.get('streamTermination') == side.get('termination'), 'LEDGER_STREAM_ADMISSION_BINDING')
    replay = None; framing_error = None
    if row.get('sseSha256') is not None:
        raw = inputs.bytes(run / 'streams' / (prefix + '.sse'), row['sseSha256'], MAX_STREAM)
        require(type(side.get('receivedBytes')) is int and type(side.get('retainedBytes')) is int
                and side['retainedBytes'] == len(raw) <= MAX_STREAM
                and len(raw) <= side['receivedBytes'] <= 2**53 - 1
                and side.get('observedBytes') == len(raw), 'SSE_BYTE_ACCOUNTING')
        if side['receivedBytes'] > MAX_STREAM:
            require(side.get('complete') is False
                    and (side.get('outerGateRefused') is True or side.get('termination', {}).get('code') == 'RESPONSE_LIMIT'),
                    'SSE_RECEIVED_LIMIT_ACCOUNTING')
        try:
            replay = replay_sse(raw, require_terminal=False)
        except AuditError as error:
            framing_error = str(error)
    else:
        require(side.get('credentialRefused') is True or side.get('partialOutputWithheld') is True,
                'UNEXPLAINED_MISSING_SSE')
    timing = validate_timing(row, side, replay)
    owned = bool(replay and isinstance(replay['id'], str) and replay['id'].strip()
                 and utf16_length(replay['id']) <= 1024 and replay['model'] == row['modelIdentifier'])
    positive = row['status'] == 'Completed'
    normal = False
    if side.get('complete') is True:
        require(side['receivedBytes'] == side['retainedBytes'], 'NORMAL_STREAM_BYTE_ACCOUNTING')
        require(replay is not None and replay['terminalFramesPresent'] and owned and row.get('httpStatus') == 200
                and row.get('outerGateRefused') is False and row.get('responseIdentityVerified') is True
                and row.get('responseIdentityCode') == 'VERIFIED' and side.get('credentialRefused') is False
                and side.get('sourceTransportComplete') is True and side.get('partialOutputOnly') is False
                and side.get('termination') is None
                and all(side.get(k) is not None for k in ['headersReceivedMs', 'firstByteReceivedMs', 'firstDataEventMs',
                    'finishReceivedMs', 'doneReceivedMs', 'httpEndedMs'])
                and side.get('transportSettledMs') <= 600_000, 'STREAM_NORMAL_TRANSPORT_GATE')
        expected = {'id': replay['id'], 'object': 'chat.completion', 'model': replay['model'],
            'choices': [{'index': 0, 'message': {'role': 'assistant', 'content': replay['content']}, 'finish_reason': replay['finishReason']}]}
        if replay['reasoning']:
            expected['choices'][0]['message']['reasoning_content'] = replay['reasoning']
        if replay['usage'] is not None:
            expected['usage'] = replay['usage']
        canonical = inputs.json(run / 'responses' / (prefix + '.json'), row.get('responseSha256'), MAX_STREAM)
        require(canonical == expected and row.get('responseFormat') == 'SSE-reconstructed-json'
                and row.get('responseId') == replay['id'] and row.get('responseModel') == replay['model']
                and row.get('finish_reason') == replay['finishReason'] and row.get('usage') == replay['usage'],
                'RECONSTRUCTED_RESPONSE_BINDING')
        normal = positive and replay['finishReason'] == 'stop' and row.get('requestSettlementKnown') is True
        if positive:
            require(normal and row.get('raw_text') == replay['content'], 'NORMAL_STOP_REQUIRED')
        else:
            require(row['status'] in ('Truncated', 'InvalidFinishReason') and 'raw_text' not in row,
                    'NONNORMAL_TERMINAL_ACCOUNTING')
    else:
        require(side.get('partialOutputOnly') is True and row['status'] != 'Completed'
                and 'raw_text' not in row and 'responseSha256' not in row
                and not (run / 'responses' / (prefix + '.json')).exists(), 'PARTIAL_RESPONSE_NOT_ADMITTED')
    if positive:
        require(normal, 'COMPLETED_ROW_WITHOUT_NORMAL_STREAM')
    return {'slot': row['slot'], 'status': row['status'], 'framingVerified': replay is not None,
            'framingRefusal': framing_error, 'terminalFramesPresent': replay['terminalFramesPresent'] if replay else False,
            'timingOrigin': 'Client sidecar consistency checks, not independently observed receive clocks.',
            'ownedResponseIdentityVerified': owned,
            'normalClientCompletionVerified': normal, 'requestSettlementKnown': row.get('requestSettlementKnown') is True,
            'partialOnly': side.get('partialOutputOnly'), 'clientTimings': timing,
            'contentCharacters': len(replay['content']) if replay else None,
            'contentUTF16CodeUnits': utf16_length(replay['content']) if replay else None,
            'contentEmpty': not replay['content'] if replay else None}


def validate_load(inputs, run, plan, config, cap, admitted):
    path = run / f'load-{cap}-admission.json'; admission = inputs.json(path)
    actual = inputs.json(run / f'load-{cap}.json')
    identifier = plan['identifiers'][str(cap)]; expected = expected_load(cap)
    require(admission.get('identifier') == identifier and admission.get('imageTokenBudget') == cap
            and admission.get('requestedLoadConfig') == expected, 'PRELOAD_ADMISSION_BINDING')
    start = wire.aware(admission['logClockLowerBoundUtc']); exact = wire.aware(admission['loadStartedUtc'])
    require(0 <= (exact - start).total_seconds() < 1, 'PRELOAD_CLOCK_QUANTIZATION')
    completed = wire.aware(actual.get('loadCompletedUtc'))
    first = min((wire.aware(r['startedUtc']) for r in admitted), default=completed)
    require(exact <= completed <= first and completed <= exact + dt.timedelta(seconds=141), 'LOAD_WINDOW')
    require(actual.get('identifier') == identifier and actual.get('imageTokenBudget') == cap
            and actual.get('modelPath') == plan['modelPath'] and actual.get('contextLength') == 32768
            and actual.get('vision') is True and actual.get('overrideEchoMatched') is True
            and actual.get('engineConfigFileModeDisabled') is True and actual.get('loadConfig') == expected
            and actual.get('actualConfigIsSDKPublicProjection') is True
            and actual.get('backendEnvironmentAbsenceVerified') is False, 'ACTUAL_LOAD_ADMISSION')
    sdk = actual.get('actualLoadConfig', {}); native = actual.get('nativeLoaded', [])
    require(sdk.get('contextLength') == 32768 and type(sdk.get('maxParallelPredictions')) is int
            and sdk['maxParallelPredictions'] == 1 and sdk.get('gpu', {}).get('ratio') in ('max', 1)
            and sdk.get('llamaCppArgumentsOverride') == expected['llamaCppArgumentsOverride']
            and not sdk.get('engineConfigFileContents') and not sdk.get('envVars'), 'SDK_LOAD_READBACK')
    info = actual.get('actualSDKModelInfo', {}); model_path = info.get('path')
    require(isinstance(model_path, str) and info.get('vision') is True, 'SDK_MODEL_IDENTITY')
    resolved = Path(model_path) if Path(model_path).is_absolute() else Path(config['modelRoot']) / model_path
    require(resolved == Path(plan['modelPath']), 'SDK_MODEL_PATH')
    require(isinstance(native, list) and len(native) == 1 and native[0].get('identifier') == identifier
            and native[0].get('engineConfigFileEnabled') is False and type(native[0].get('parallel')) is int
            and native[0]['parallel'] == 1, 'NATIVE_LOAD_READBACK')
    return admission, start, first


def clean_sets(value):
    if isinstance(value, set):
        return sorted(value)
    if isinstance(value, dict):
        return {k: clean_sets(v) for k, v in value.items()}
    if isinstance(value, list):
        return [clean_sets(v) for v in value]
    return value


def audit(planpath, plansha, ledgerpath, ledgersha, cohortpath, cohortsha, configpath, configsha,
          guardpath, guardsha, out, independent=None, independent_sha=None, timezone='America/Chicago',
          *, trusted_cohort_sha=SEALED_COHORT, trusted_config_sha=CONFIG_SHA):
    """Pure explicit-file entry. Trust-hash overrides are generated-test-only, not CLI options."""
    out = Path(out)
    require(not out.exists(), 'FRESH_OUTPUT_REQUIRED')
    inputs = Inputs(); own_source = digest(Path(__file__))
    for filename, expected in SOURCE_PINS.items():
        inputs.pin(Path(__file__).with_name(filename), expected)
    inputs.pin(Path(__file__), own_source)
    require(cohortsha == trusted_cohort_sha and configsha == trusted_config_sha, 'REGISTERED_INPUT_TRUST_REQUIRED')
    plan = inputs.json(planpath, plansha); rows = inputs.json(ledgerpath, ledgersha)
    cohort = inputs.json(cohortpath, cohortsha); config = inputs.json(configpath, configsha)
    require(Path(planpath).parent.absolute() == Path(ledgerpath).parent.absolute(), 'SAME_EXECUTION_DIRECTORY_REQUIRED')
    run = Path(ledgerpath).parent.absolute()
    require(config.get('protocol') == 'SL-MSS-BUDGET-TRACE-1' and config.get('modelKey') == 'qwen3-vl-8b-instruct'
            and Path(config.get('cohortPath', '')).absolute() == Path(cohortpath).absolute(), 'REGISTERED_CONFIG_REQUIRED')
    selected = validate_identities(plan, rows, cohort, config, cohortsha, configsha)
    # Guard boundary is mandatory before any mutable-origin log parsing. We never follow
    # sourcePath metadata to the original logs and never read a credential locator.
    settled_after = max((wire.aware(r['startedUtc']) + dt.timedelta(seconds=r.get('elapsedSeconds', 600))
                         for r in rows if r.get('startedUtc') is not None), default=wire.aware(plan['campaignStartedUtc']))
    logs, auth_admission = guarded_logs(inputs, guardpath, guardsha, run / 'auth-admission.json', settled_after)
    require(auth_admission.get('configSha256') == configsha, 'GUARD_CONFIG_BINDING')
    errors = []
    def record(code, **where):
        errors.append({'code': code, **where})
    boundary = {'verified': False, 'positive': False, 'cleanup': False, 'closure': False,
                'knownRequestSettlement': False, 'knownLoadSettlement': False}
    try:
        boundary = completion_boundary(inputs, run, plan, rows)
    except (AuditError, KeyError, TypeError, ValueError, OSError):
        record('COMPLETION_OR_LIFECYCLE_BINDING_REFUSED')
    verified_requests, stream_records, stream_normal = set(), [], set()
    failed_seen = False
    previous_end = None
    for row in rows:
        slot = row['slot']; admitted = row.get('startedUtc') is not None
        if not admitted:
            if row['status'] != 'NotAttempted' or any(k in row for k in
                    ('requestSha256', 'responseSha256', 'raw_text', 'sseSha256', 'imageSha256')):
                record('UNADMITTED_ROW_ACCOUNTING', slot=slot)
            prefix = f'{slot:03d}'
            if any((run / directory / (prefix + suffix)).exists() for directory, suffix in
                    [('requests', '.json'), ('responses', '.json'), ('streams', '.sse'), ('streams', '.json')]):
                record('UNADMITTED_ROW_ARTIFACTS', slot=slot)
            continue
        if failed_seen:
            record('CONTINUATION_AFTER_NONNORMAL_OUTCOME', slot=slot)
        if row['status'] != 'Completed':
            failed_seen = True
        try:
            require(row['status'] != 'NotAttempted', 'ADMITTED_ROW_MARKED_UNTOUCHED')
            validate_request(inputs, run, row, selected[row['sourceSlug']], plan)
            started = wire.aware(row['startedUtc'])
            require(previous_end is None or started >= previous_end, 'OVERLAPPING_CLIENT_REQUESTS')
            previous_end = started + dt.timedelta(seconds=row['elapsedSeconds'])
            verified_requests.add(slot)
        except (AuditError, KeyError, TypeError, ValueError, OSError):
            record('REQUEST_BYTES_OR_ADMISSION_REFUSED', slot=slot)
        try:
            stream = validate_stream(inputs, run, row)
            stream_records.append(stream)
            if stream['normalClientCompletionVerified']:
                stream_normal.add(slot)
        except (AuditError, KeyError, TypeError, ValueError, OSError):
            record('STREAM_BYTES_OR_COMPLETION_REFUSED', slot=slot)
    arms, records = {}, []
    for cap in (4096, 8192):
        identifier = plan['identifiers'][str(cap)]
        arm_rows = [r for r in rows if r['imageTokenBudget'] == cap]
        admitted = [r for r in arm_rows if r.get('startedUtc') is not None]
        arm = {'identifier': identifier, 'imageTokenBudget': cap, 'planned': 6, 'admitted': len(admitted),
               'normalStops': sum(r['slot'] in stream_normal for r in arm_rows), 'gridRecords': 0,
               'actualLoadReadbacksVerified': False, 'loadMetadataVerified': False}
        arms[str(cap)] = arm
        try:
            admission, start, first = validate_load(inputs, run, plan, config, cap, admitted)
            arm['actualLoadReadbacksVerified'] = True
            events, foreign, parsed_logs, _ = wire.parse_events(logs, identifier, start, first, plan['modelPath'], timezone)
            require(len(events) == len(admitted), 'OWNED_GRID_ADMISSION_COUNT')
            for entry in parsed_logs:
                require(inputs.pins[str(Path(entry['sourcePath']).absolute())]['sha256'] == entry['sha256'], 'SAFE_LOG_PARSE_BINDING')
            raw_manifest = [{'path': str(path), 'sha256': inputs.pins[str(path.absolute())]['sha256']} for path in logs]
            section, chats = load.extract_sections(raw_manifest, plan['modelPath'], plan['projectorPath'], start, first,
                                                   identifier, timezone)
            fields = section['fields']
            arm['loadFields'] = fields
            arm['loadMetadataVerified'] = (fields.get('projector') == 'qwen3vl_merger' and fields.get('patch_size') == 16
                and fields.get('n_merge') == 2 and fields.get('image_min_pixels') == 8192
                and fields.get('image_max_pixels') == cap * 1024)
            require(arm['loadMetadataVerified'], 'ACTUAL_VISION_CAP_MISMATCH')
            arm['loadSection'] = section
            valid_rows = [r for r in admitted if r['slot'] in verified_requests]
            require(len(valid_rows) == len(admitted), 'GRID_REQUEST_BINDING_MISSING')
            # Both registered owned IDs are separately counted/joined, and client
            # admissions above are globally nonoverlapping. The next owned arm
            # is not an unrelated request inside a second-quantized boundary.
            unrelated = [e for e in foreign if e.get('modelIdentifier') not in plan['identifiers'].values()]
            matched = budget.joined(valid_rows, events, unrelated, timezone) if valid_rows else []
            for entry in matched:
                row = rows[entry['slot']]
                entry['status'] = row['status']
                entry['normalClientCompletionVerified'] = row['slot'] in stream_normal
                entry['supplementalOnly'] = row['slot'] not in stream_normal
            records.extend(matched); arm['gridRecords'] = len(matched)
        except (AuditError, KeyError, TypeError, ValueError, OSError):
            record('ARM_LOAD_OR_GRID_REFUSED', imageTokenBudget=cap)
    pairs = []
    for source in ORDER:
        low = next((r for r in records if r['sourceSlug'] == source and r['imageTokenBudget'] == 4096), None)
        high = next((r for r in records if r['sourceSlug'] == source and r['imageTokenBudget'] == 8192), None)
        increase = bool(low and high and low['imageSha256'] == high['imageSha256']
                        and high['imageTokens'] > low['imageTokens']
                        and (low['role'] == 'print' or 5 * high['imageTokens'] >= 9 * low['imageTokens']))
        normal_pair = bool(low and high and low['normalClientCompletionVerified'] and high['normalClientCompletionVerified'])
        pairs.append({'sourceSlug': source, 'lowTokens': low['imageTokens'] if low else None,
            'highTokens': high['imageTokens'] if high else None,
            'ratio': high['imageTokens'] / low['imageTokens'] if low and high else None,
            'gridIncreaseCriteriaMet': increase, 'bothNormalResponses': normal_pair, 'passed': increase and normal_pair})
    independent_ok = False
    if independent is not None:
        try:
            inputs.json(independent, independent_sha)
            require(Path(config['lms']).is_absolute(), 'INDEPENDENT_CLI_PATH')
            inputs.pin(config['lms'], config['lmsSha256'], 100_000_000)
            check = inputs.json(independent, independent_sha)
            require(check.get('command') == [config['lms'], 'ps', '--json'], 'INDEPENDENT_CLI_COMMAND')
            independent_ok = budget.independent_cleanup(Path(independent), independent_sha, plan, rows)
        except (AuditError, KeyError, TypeError, ValueError, OSError):
            record('INDEPENDENT_FINAL_CLEANUP_REFUSED')
    complete = (len(stream_normal) == 12 and len(verified_requests) == 12 and len(records) == 12
                and all(a['actualLoadReadbacksVerified'] and a['loadMetadataVerified'] for a in arms.values())
                and boundary['verified'] and boundary['positive'] and not errors)
    result = {'protocol': PROTOCOL, 'studyProtocol': STUDY, 'complete': complete, 'plannedRequests': 12,
        'observedAdmissions': sum(r.get('startedUtc') is not None for r in rows),
        'normalStops': sum(r['status'] == 'Completed' for r in rows), 'verifiedNormalClientCompletions': len(stream_normal),
        'statusCounts': dict(Counter(r['status'] for r in rows)), 'requestBytesVerified': len(verified_requests),
        'streamRecords': stream_records, 'records': records, 'arms': arms, 'pairs': pairs,
        'completionBindingsVerified': boundary['verified'], 'primaryRunSuccess': boundary['positive'],
        'primaryCleanupVerified': boundary['cleanup'], 'knownRequestSettlement': boundary['knownRequestSettlement'],
        'knownLoadSettlement': boundary['knownLoadSettlement'], 'independentFinalCleanupVerified': independent_ok,
        'inputClosureVerified': boundary['closure'], 'guardedLogBoundaryVerified': True,
        'appliedBudgetProven': complete and boundary['cleanup'] and boundary['closure'] and independent_ok
                              and all(p['passed'] for p in pairs),
        'outcomes': [{k: r.get(k) for k in ['slot', 'stimulusId', 'sourceSlug', 'imageTokenBudget', 'modelIdentifier',
             'status', 'httpStatus', 'finish_reason', 'requestSettlementKnown', 'outerGateRefused',
             'responseIdentityVerified', 'imageSha256', 'requestSha256', 'sseSha256', 'responseSha256']} for r in rows],
        'rawLogs': [{'path': str(path), 'sha256': inputs.pins[str(path.absolute())]['sha256'],
                     'bytes': path.stat().st_size} for path in logs],
        'errors': errors, 'inputs': inputs.pins, 'sourcePins': SOURCE_PINS, 'extractorSha256': own_source,
        'qualityAcceptanceAsserted': False, 'training': False,
        'limitations': ['Exact registered engineering route only, not OCR accuracy or model adoption.',
            'Raw SSE replay verifies framing and retained bytes; client receive clocks are consistency-checked observations.',
            'First content includes possible buffering and is not exact server prefill/first-token time.',
            'Client RSS is sampled Node RSS, not backend/GPU/true peak or resource acceptance.',
            'Failed/partial grids remain supplemental; later server terminal logs never rescue client failure.',
            'Guarded snapshots are credential-checked within declared guard scope, not content-redacted publications.']}
    inputs.close()
    require(digest(Path(__file__)) == own_source, 'EXTRACTOR_CHANGED_DURING_AUDIT')
    out.mkdir(parents=True, mode=0o700)
    (out / 'runtime-evidence.json').write_text(json.dumps(clean_sets(result), indent=2) + '\n')
    return clean_sets(result)


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    for key in ('plan', 'ledger', 'cohort', 'config', 'guard-receipt', 'out'):
        parser.add_argument('--' + key, type=Path, required=True)
    for key in ('plan-sha256', 'ledger-sha256', 'cohort-sha256', 'config-sha256', 'guard-receipt-sha256'):
        parser.add_argument('--' + key, required=True)
    parser.add_argument('--independent-cleanup', type=Path)
    parser.add_argument('--independent-cleanup-sha256')
    parser.add_argument('--timezone', default='America/Chicago')
    args = parser.parse_args(argv)
    if bool(args.independent_cleanup) != bool(args.independent_cleanup_sha256):
        parser.error('Independent cleanup requires a path and checksum')
    result = audit(args.plan.absolute(), args.plan_sha256, args.ledger.absolute(), args.ledger_sha256,
        args.cohort.absolute(), args.cohort_sha256, args.config.absolute(), args.config_sha256,
        args.guard_receipt.absolute(), args.guard_receipt_sha256, args.out.absolute(),
        args.independent_cleanup.absolute() if args.independent_cleanup else None,
        args.independent_cleanup_sha256, args.timezone)
    print(json.dumps({k: result[k] for k in ['complete', 'plannedRequests', 'observedAdmissions', 'normalStops',
        'verifiedNormalClientCompletions', 'primaryCleanupVerified', 'independentFinalCleanupVerified',
        'inputClosureVerified', 'appliedBudgetProven']}))


if __name__ == '__main__':
    try:
        main()
    except (AuditError, KeyError, TypeError, ValueError, OSError):
        print(json.dumps({'complete': False, 'diagnostic': 'STREAM_RUNTIME_AUDIT_REFUSED'}))
        raise SystemExit(1)
