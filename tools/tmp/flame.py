import json,sys
d=json.load(open(sys.argv[1],encoding='utf-8')); F=[f['name'] for f in d['shared']['frames']]; T=float(sys.argv[2])
best=None
for p in d['profiles']:
    names={F[e['frame']] for e in p['events']}
    if any('Foldy.App.App.Main' in n for n in names): best=p
p=best; root={'n':'root','t':0,'c':{}}; st=[root]; last=p['events'][0]['at']
for e in p['events']:
    dt=e['at']-last; last=e['at']
    for n in {id(x):x for x in st}.values(): n['t']+=dt
    if e['type']=='O':
        n=F[e['frame']]; st.append(st[-1]['c'].setdefault(n,{'n':n,'t':0,'c':{}}))
    else: st.pop()
print('unit',p['unit'],'total',root['t'])
def sh(n): return n.split('(')[0].replace('PresentationFramework','PF').replace('PresentationCore','PC').replace('System.Private.CoreLib','CL')[:150]
def show(n,d):
    skipped=0
    while True:
        k=[c for c in n['c'].values() if c['t']>=T]
        if len(k)==1 and k[0]['t']>n['t']-T and not ('Foldy' in k[0]['n']): n=k[0]; skipped+=1
        else: break
    print(f"{'  '*d}{n['t']:.0f} {sh(n['n'])}")
    if d<45:
        for c in sorted(n['c'].values(),key=lambda c:-c['t']):
            if c['t']>=T: show(c,d+1)
show(root,0)
inc={}
def acc(n,seen):
    new=n['n'] not in seen
    if new: inc[n['n']]=inc.get(n['n'],0)+n['t']; seen=seen|{n['n']}
    for c in n['c'].values(): acc(c,seen)
sys.setrecursionlimit(9999)
acc(root,frozenset())
print('--- inclusive')
for n,t in sorted(inc.items(),key=lambda x:-x[1])[:260]: print(f"{t:.0f} {sh(n)}")
