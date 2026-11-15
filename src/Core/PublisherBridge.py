"""Invoke the reviewed existing GitFlow owner. This is an adapter, never a scheduler."""
import contextlib
import hashlib
import importlib
import json
import os
import re
from pathlib import Path
import sys


def main():
    """Verify reviewed bytes again before importing the owner's complete immutable module family."""
    review_path = Path(sys.argv[1])
    payload = json.loads(review_path.read_text(encoding='utf-8-sig'))
    plan = payload['plan']
    directory = review_path.parent
    with (directory / 'controller.log').open('a', encoding='utf-8') as log:
        with contextlib.redirect_stdout(log), contextlib.redirect_stderr(log):
            try:
                for name, expected in plan['Files'].items():
                    with Path(name).open('rb') as source:
                        if hashlib.file_digest(source, 'sha256').hexdigest().upper() != expected:
                            raise RuntimeError('Reviewed publisher bytes changed before import.')
                sys.path.insert(0, str(Path(plan['Runner']).parent))
                q = importlib.import_module('GitFlowQueue')
                root = q.plain(plan['Repository'])
                if str(q.common(root)).casefold().replace('\\', '/') != plan['CommonDirectory'].casefold().replace('\\', '/'):
                    raise RuntimeError('Repository common storage changed.')
                config = q.configuration(root)
                with (q.common(root) / 'gameforge_queue/configuration.json').open('rb') as source:
                    if hashlib.file_digest(source, 'sha256').hexdigest().upper() != plan['ConfigurationHash']:
                        raise RuntimeError('Publisher configuration changed.')
                if config['remote'] != plan['Remote']:
                    raise RuntimeError('Publisher remote changed.')
                identity = q.digest(config)
                action = plan['Action']
                if action in {'submit', 'start-service'} and config.get('policy', {}).get('repair', {}).get('enabled') and (not payload.get('providerUsageConfirmed') or not payload.get('providerAccount', '').strip()):
                    raise RuntimeError('Actual configured provider policy requires explicit account/usage acknowledgement.')
                if action == 'submit':
                    result = q.submit_source(root, plan['Remote'], plan['Source'], plan['Title'], plan['Size'], plan['Summary'], plan['Dependencies'])
                    state, detail = 'SUBMITTED', 'Existing owner request ' + result['id'] + ' reports ' + result['state'] + '. Submission is not integration.'
                elif action == 'request-stop':
                    q.durable(q.common(root) / 'gameforge_queue/stop.json', dict(schema=q.SCHEMA, requested_utc=q.utc()))
                    state, detail = 'STOP_REQUESTED', 'Graceful stop requested. Current owned work may finish/publish. Stopped ownership has not been proven.'
                elif action == 'resume-service':
                    result = q.resume_service(root, identity)
                    state, detail = result['state'], result['detail'] + ' No service was launched.'
                elif action == 'start-service':
                    if plan['ProviderUsage'] and (not payload.get('providerUsageConfirmed') or not payload.get('providerAccount', '').strip()):
                        raise RuntimeError('Provider usage acknowledgement is missing.')
                    # The actual existing service owns its local lock, shared lease, queue selection and publication.
                    q.serve(root, identity)
                    state, detail = 'SERVICE_EXITED', 'The existing publisher service exited; inspect its actual state and retained history.'
                else:
                    raise RuntimeError('Unsupported publisher action.')
                (directory / 'outcome.json').write_text(json.dumps(dict(state=state, detail=detail), indent=2), encoding='utf-8')
                return 0
            except Exception as error:
                message = re.sub(r'(?i)(?:https?|ssh)://[^\s]+|bearer\s+\S+|(?:token|password|secret|api[_-]?key)\s*[:=]\s*\S+|(?:gh[pousr]_[A-Za-z0-9_]+|sk-[A-Za-z0-9_-]+)', '[redacted]', str(error))
                print(type(error).__name__ + ': ' + message[:2000])
                (directory / 'outcome.json').write_text(json.dumps(dict(state='FAILED', detail='Existing publisher refused/failed the reviewed action. Inspect local controller.log; no retry was started.')), encoding='utf-8')
                return 1


if __name__ == '__main__':
    sys.exit(main())
