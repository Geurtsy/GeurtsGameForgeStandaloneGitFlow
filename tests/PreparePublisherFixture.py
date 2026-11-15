"""Configure only the supplied disposable Git repository using a copied official publisher."""
import json
from pathlib import Path
import sys


def main():
    """Create a no-provider policy and integrated history record; never import a live deployment."""
    root, bundle, workspace = map(Path, sys.argv[1:4])
    sys.path.insert(0, str(bundle))
    import GitFlowQueue as q
    policy = dict(schema=1, version_file='version.txt', checks=[dict(name='compilation', kind='compilation', command=[sys.executable, '-c', 'print("synthetic compilation")'], inputs=['.'], timeout_seconds=30)], repair=dict(enabled=False))
    config = q.configure(root, 'origin', workspace, policy)
    source = q.git(root, 'rev-parse', 'HEAD')
    value = dict(schema=1, id='request_' + source, source=source, base=source, title='Preserved historical fixture', summary='Synthetic content only', state='integrated', version='0.1.0', submitted_utc=q.utc(), attempts=[dict(state='integrated', candidate=source)])
    control = q.object_commit(root, source, value, 'Synthetic existing history', artifacts={'receipt.json': b'{"history":"preserve exact fixture bytes"}\n'})
    q.git(root, 'push', 'origin', control + ':' + q.PREFIX + value['id'])
    print(json.dumps(dict(configuration=config, historical_control=control, historical_request=value['id'])))


if __name__ == '__main__':
    main()
