"""Infinity Toolkit 6.0.0. Offline staging only. Python 3.10+ standard library."""
import argparse, csv, hashlib, io, json, shutil, tempfile, zipfile
from pathlib import Path
PINS = {'Infinity-Toolkit-6.0.0-Pillars-of-Eternity.zip': [8228404, 'd9ae795fd19e770777d37fb66f784b17b2b605b2a62da819dc5632765ba191e4'], 'Infinity-Toolkit-6.0.0-Tyranny.zip': [14995380, 'c39a214bce30577b45c6fa10e6c08e290e568306485315c2f1221062914e4a66'], 'Infinity-Toolkit-6.0.0-Deadfire.zip': [9065683, 'c4c30f5e51e925156f8757e1f4fa9b768f13b8bf8f3f3be9c352db4f93590601'], 'Infinity-Toolkit-6.0.0-Torment.zip': [446016, '4e184df0dec815f8c0f7e4b16ce06b508a05837e688e9f5e9675003689506e57']}
def check(ok,message):
    if not ok:raise ValueError(message)
def sha(data):return hashlib.sha256(data).hexdigest()
def digest(f):
    h=hashlib.sha256()
    with f.open('rb') as stream:
        for buf in iter(lambda:stream.read(1048576),b''):h.update(buf)
    return h.hexdigest()
def reference(folder,profiles):
    names={p['exe'] for p in profiles}
    if 'Tyranny.exe' in names and not (folder/'Tyranny.exe').is_file():names.add('Tyranny64.exe')
    found=[f/exe for f in [folder,folder/'WIN'] for exe in names if (f/exe).is_file()]
    check(len(found)==1,'Select one game root, or the Torment WIN folder.')
    player=found[0]
    code=player.parent/profiles[0]['managed']
    pair=digest(code),digest(code.with_name('Assembly-CSharp-firstpass.dll'))
    matches=[p for p in profiles if pair==(p['managedHash'],p['firstpassHash'])]
    check(matches,'No matching managed build. Leave this installation unchanged.')
    h=digest(player)
    exact=[p for p in profiles if p['exeHash']==h and p['exe']==player.name]
    if exact:
        check(exact[0] in matches,'Mixed game build.')
        if exact[0].get('player64'):
            check(digest(player.parent/'Tyranny64.exe')==exact[0]['player64'],'Unexpected Tyranny64.exe.')
        return exact[0]['store']+' '+exact[0]['version']+' reference files matched.'
    with player.open('rb') as f:
        check(f.read(2)==b'MZ','Unknown Windows executable.')
        f.seek(60)
        offset=int.from_bytes(f.read(4),'little')
        f.seek(offset)
        check(f.read(6)==b'PE\x00\x00\x64\x86','Windows x64 required.')
    return 'Local x64 player, matching managed reference '+matches[0]['version']+'. Store integration unverified.'
def stage(archive,mode,dest,first=None,game_root=None):
    check(not dest.exists() and not dest.is_symlink() and dest.parent.is_dir(),'Choose a new directory with an existing parent.')
    check(archive.name in PINS,'Use the exact distribution filename.')
    check(archive.stat().st_size==PINS[archive.name][0],'Unexpected download size.')
    data=archive.read_bytes()
    check(sha(data)==PINS[archive.name][1],'Checksum mismatch. Obtain the original release ZIP.')
    with zipfile.ZipFile(io.BytesIO(data)) as z:
        profiles=json.loads(z.read('Builds.json'))
        if game_root:
            print(reference(game_root,profiles))
            check(not dest.resolve().is_relative_to(game_root.resolve()),'Choose a staging path outside the game.')
        check(first is None or profiles[0]['game']=='Tsunami','First playthrough is for Torment only.')
        check(first is not None or profiles[0]['game']!='Tsunami','Select --first for a new Torment profile or --standard for the original expanded defaults.')
        rows=csv.DictReader(io.StringIO(z.read('Install.tsv').decode('utf8')),delimiter='\t')
        files={}
        for r in rows:
            if r['Layout']!=mode or r['Preset'] not in ('All','First' if first else 'Standard'):continue
            name=r['Destination']
            check(name and all(x not in ('','.','..') and ':' not in x and '\\' not in x for x in name.split('/')),'Invalid relative destination.')
            check(name.casefold() not in files,'Repeated destination.')
            b=z.read(r['File'])
            check(sha(b)==r['SHA256'],'Invalid payload.')
            files[name.casefold()]=(name,b)
        check(files,'Unknown layout.')
        with tempfile.TemporaryDirectory(dir=dest.parent) as temp:
            new=Path(temp)/'payload'
            for n,b in sorted(files.values(),key=lambda t:t[0].endswith('.enabled')):
                f=new/n
                f.parent.mkdir(parents=True,exist_ok=True)
                f.write_bytes(b)
                check(digest(f)==sha(b),'Output verification failed.')
            check(not dest.exists() and not dest.is_symlink(),'Destination already in use.')
            new.rename(dest)
        print('Verified',len(files),'files for',mode,'in',dest)
        print('Staging only. Read START-HERE.md in the download before copying anything. Supply loaders separately.')

# BEGIN INFINITY READ ONLY DIAGNOSTICS
# Integrated after stage(), sharing its release pins, hash helpers and imports.
import configparser
import os
import stat
import sys
from xml.etree import ElementTree as ET

_BE = 'BepInEx'
_U = 'UMM'
_CO = 'Coexistence'
_BEP = 'BepInEx/core/'
_BOOT = _BEP + 'BepInEx.Preloader.dll'
_BCFG = 'BepInEx/config/BepInEx.cfg'
_NAMES = {'Aeternum':'Pillars of Eternity', 'Meridian':'Deadfire', 'Imperium':'Tyranny', 'Tsunami':'Torment'}
_PLUGIN_IDS = {
    'Aeternum': ('NewIEMod.Diagnostics', 'InfinityWatcher.Manager'),
    'Meridian': ('unityconsole.reforged', 'unityconsole.reforged.ummbridge'),
    'Imperium': ('imperium.fatebinders-toolkit',),
    'Tsunami': ('org.jecs.projecttsunami', 'org.jecs.projecttsunami.bridge')
}
# Several packages supply identical proxy binaries. Ownership comes from the target.
_PINS = {
    'BepInEx 5.4.23.6': '780f175821781c14fdc349bf214603b7bab594ac556aecb1f6679b80248133f0',
    'BepInEx 5.4.23.5': '8255b28902886085c578b9e427d3073c97002db85176d2090cdeda90ef14ce70',
    'Preloader 5.4.23.6': '80abc22c8d77622f1af422686749f572a8ee6606b922b8346fe110c0f628817c',
    'Preloader 5.4.23.5': '55d3895351a9d16b63b6f35f1c01b44ac650979e853d0bd3a442b92a082af64f',
    'Unity Mod Manager 0.33.4': 'c5ed5617457f597d7befb272f9fe311d7128c647fd427a114c197bea13475239',
    'Unity Mod Manager 0.33.5': '5fb431c3a65bed0fe29162cc7d7f6548dc52b30435e8518dcd46bce60ea0948e',
    'Harmony 2.2.2.0': '9611251f080e4855cd9d5fa54b5e56034df25b70b374c49ba09550b08a1bf875',
    'HarmonyX 2.9.0.0': '1a21cc03424fc82c3dd1346905d16494536b9595ae4162228d99fb7c285c1031',
    'dnlib': '54c7968cfbdda0e9fddfa0f844d2dbef3bb3a5a4d2d7462d5413eac3fd0614ca',
    'Newtonsoft.Json': 'f0c07af0e84d4dd4da4bd7823ba4535bc0481b3bf623ed40b659b68147a6bb75',
    'Proxy A': '0f39399eba05dea9419781187ae2a6b0555afcdf1859f1319b6213be7729013b',
    'Proxy B': '8c6cdbc38836dee87e3368f5de1994d7c0ccebf29e4ce7aba3c0981f9375412c'
}

def _arch(path):
    with path.open('rb') as f:
        if f.read(2) != b'MZ':
            return 'unknown'
        f.seek(60)
        f.seek(int.from_bytes(f.read(4),'little'))
        if f.read(4) != b'PE\x00\x00':
            return 'unknown'
        return {b'\x64\x86':'x64', b'\x4c\x01':'x86', b'\x64\xaa':'ARM64'}.get(f.read(2),'unknown')

def _link(path):
    try:
        s = path.lstat()
        return stat.S_ISLNK(s.st_mode) or bool(getattr(s,'st_file_attributes',0) & 1024)
    except FileNotFoundError:
        return False

def _read_text(path):
    with path.open('rb') as f:
        buf = f.read(1048577)
    if len(buf)>1048576 or b'\0' in buf:
        raise ValueError('Invalid configuration')
    return buf.decode('utf-8-sig')

def _release(archive):
    check(archive.name in PINS and archive.stat().st_size==PINS[archive.name][0],'Use the original ZIP.')
    data=archive.read_bytes()
    check(sha(data)==PINS[archive.name][1],'Incorrect download or helper.')
    with zipfile.ZipFile(io.BytesIO(data)) as z:
        profiles=json.loads(z.read('Builds.json'))
        rows=list(csv.DictReader(io.StringIO(z.read('Install.tsv').decode('utf8')),delimiter='\t'))
        known=set()
        for r in rows:
            n=r['Destination']
            check(all(s not in ('','.','..') and ':' not in s and '\\' not in s for s in n.split('/')),'Invalid destination.')
            if r['File'] not in known:
                check(sha(z.read(r['File']))==r['SHA256'],'Invalid package file.')
                known.add(r['File'])
        return profiles,rows

class _Inspector:
    def __init__(self, profiles, rows, mode, first):
        self.profiles=profiles
        self.game=game=profiles[0]['game']
        check(game in _NAMES and mode in (_BE,_U,_CO),'Unknown game or mode.')
        check((game=='Tsunami') == (first is not None),'Choose a Torment preset for Torment only.')
        self.mode=mode
        self.first=first
        self.manager=Path(profiles[0]['managed']).parent.as_posix()+'/UnityModManager/'
        self.umm=self.manager+'UnityModManager.dll'
        self.want={}
        self.mods={}
        self.layouts={_BE:set(),_U:set(),_CO:set()}
        self.all={}
        for r in rows:
            n=r['Destination']
            self.all.setdefault(n,set()).add(r['SHA256'])
            if n.lower().endswith(('.enabled','.dll','/info.json')):
                self.mods[n.lower()]=n
                self.layouts[r['Layout']].add(n)
            if r['Layout']==mode and r['Preset'] in ('All','First' if first else 'Standard'):
                check(n.casefold() not in {k.casefold() for k in self.want},'Repeated destination.')
                self.want[n]=r['SHA256']
        check(any(p.endswith('.dll') for p in self.want) and any(p.endswith('/en.xml') for p in self.want),
              'Invalid payload map.')

    def issue(self, code, action, path='', level='error'):
        self.report['findings'].append(dict(severity=level,code=code,file=path,recovery=action))

    def regular(self,n):
        if n not in self.files:
            path=self.root
            for part in n.split('/'):
                path=path/part
                if _link(path):
                    self.issue('link','Inspect links or junctions manually outside the selected root.',n)
                    self.files[n]=None
                    return None
            self.files[n]=path if path.is_file() else None
        return self.files[n]

    def hashed(self,n):
        if n not in self.hashes:
            path=self.regular(n)
            self.hashes[n]=digest(path) if path else None
        return self.hashes[n]

    def dep(self,n,expected,code):
        actual=self.hashed(n)
        if actual!=_PINS[expected]:
            self.issue(code,('Restore ' if not actual else 'Check version or changes and restore ')+expected+'.',n)

    def ini(self,n):
        path=self.regular(n)
        if path:
            if not (path.stat().st_mode & stat.S_IWRITE):
                self.issue('readonly','Keep the original. Check write permissions before saving changes.',n,'warning')
            try:
                c=configparser.ConfigParser(interpolation=None,default_section='__unused__')
                c.read_string(_read_text(path))
                if c.defaults() or len({k.lower() for k in c.sections()})!=len(c.sections()):
                    raise ValueError('Ambiguous sections')
                return {k.lower():dict(c[k]) for k in c.sections()}
            except (configparser.Error,ValueError):
                self.issue('invalid_configuration','Back up and merge settings into a clean configuration.',n)
        else:
            self.issue('missing_configuration','Restore the configuration for this loader and game.',n)
        return {}

    def proxy(self,bep):
        proxy=self.regular('winhttp.dll')
        arch=_arch(proxy) if proxy else 'absent'
        self.report['proxyArchitecture']=arch
        if arch!='x64':
            self.issue('missing_proxy' if not proxy else 'proxy_architecture','Restore the selected loader’s x64 proxy.','winhttp.dll')
        else:
            expected='Proxy B' if (self.game=='Tsunami' if bep else self.game!='Imperium') else 'Proxy A'
            if self.hashed('winhttp.dll')!=_PINS[expected]:
                self.issue('proxy_hash','Verify the proxy against the selected loader package.','winhttp.dll')
        if self.game=='Tsunami' and self.mode==_CO:
            for n,h in (('doorstop_config.ini','4d5c6dfa0f771c6a5b1b0c559aca0bd0ece7d08b08fff894708dc3b73ce73cfc'),
                        ('.doorstop_version','75a2f501000d4fe28f74bc7ee66dae5581959d28b6c44f0c1b0c05cd5ba261e6')):
                if self.hashed(n)!=h:
                    self.issue('startup_pin','Use the unedited original from BepInEx 5.4.23.5 for Torment coexistence.',n)
            for n in ('version.dll','winmm.dll','dinput8.dll','doorstop.dll','TidesOfNumenera_Data/Managed/UnityModManager.dll','TidesOfNumenera_Data/Managed/dnlib.dll'):
                if self.regular(n):
                    self.issue('competing_startup','Torment cannot start in paired mode with this file. Identify and back it up before moving it.',n)
        ini=self.ini('doorstop_config.ini')
        general=ini.get('general',{})
        other=ini.get('unitydoorstop',{})
        targets=[s[k].replace('\\','/').lower() for s in (general,other) for k in ('target_assembly','targetassembly') if k in s]
        enabled=[s['enabled'].lower() for s in (general,other) if 'enabled' in s]
        target=targets[0] if len(targets)==1 else ''
        owner={_BOOT.lower():_BE,self.umm.lower():_U}.get(target,'unknown')
        self.report['doorstopTarget']={_BE:_BOOT,_U:self.umm}.get(owner,'unknown or ambiguous')
        self.report['configuredStartup']=owner if enabled==['true'] else 'disabled or ambiguous'
        if self.report['configuredStartup']!=(_BE if bep else _U) or 'general' not in ini or 'target_assembly' not in general:
            self.issue('doorstop_target','Use one [General] section, enabled = true and target_assembly = '+(_BOOT if bep else self.umm)+'.','doorstop_config.ini')
        override=ini.get('unitymono',{}).get('dll_search_path_override','').replace('\\','/').strip('/').lower()
        if (bep and override!=('data/managed' if self.game=='Imperium' else '')) or (not bep and override):
            self.issue('mono_path','Set [UnityMono] dll_search_path_override to '+('Data/Managed.' if self.game=='Imperium' and bep else 'blank.'),'doorstop_config.ini')
        for candidate in ('version.dll','dinput8.dll','dxgi.dll','winmm.dll','doorstop_config.xml','doorstop_config.ini.bak'):
            if self.regular(candidate):
                self.issue('review_proxy','Check the file’s origin and any competing startup hooks before changing it.',candidate,'warning')
        if bep:
            engine=('UnityEngine.dll','MonoBehaviour','.cctor') if self.game in ('Imperium','Tsunami') else ('UnityEngine.CoreModule.dll','Application','.cctor')
            cfg=self.ini(_BCFG)
            entry=cfg.get('preloader.entrypoint',{})
            if tuple(entry.get(k) for k in ('assembly','type','method'))!=engine:
                self.issue('entrypoint','Set [Preloader.Entrypoint] Assembly, Type and Method to '+', '.join(engine)+'.',_BCFG)
            if cfg.get('logging.disk',{}).get('enabled','true').lower()!='true':
                self.issue('disk_log','Review [Logging.Disk] Enabled before using a missing log as evidence.',_BCFG,'warning')

    def manager_config(self):
        n=self.manager+'Config.xml'
        path=self.regular(n)
        if not path:
            self.issue('manager_config','Install the matching game’s Config.xml in the manager folder.',n)
            return
        if self.game=='Aeternum' and self.hashed(n)!='b02f4d0c0e8f0130aec98111355c131ad0d93d00cbac95d016c504e97f0ce021':
            self.issue('manager_pin','Copy SETUP-Config.xml without editing or reformatting it.',n)
        if self.game=='Tsunami' and self.mode==_CO and self.hashed(n)!='99aaeba2b938d59afd941803ef24d2dbb4d273e52ef40d371e459a581ba39a19':
            self.issue('manager_pin','Restore SETUP-Config.xml without editing or reformatting it.',n)
        if not (path.stat().st_mode & stat.S_IWRITE):
            self.issue('readonly','Preserve this profile before attempting edits.',n,'warning')
        try:
            text=_read_text(path)
            if '<!' in text:
                raise ValueError()
            root=ET.fromstring(text)
            entry,start={
                'Aeternum':('[Assembly-CSharp.dll]GameState.cctor:After','[Assembly-CSharp.dll]GameState.Awake:After'),
                'Meridian':('[UnityEngine.UI.dll]UnityEngine.Canvas.cctor:Before','[Assembly-CSharp.dll]Game.GameState.Awake:After'),
                'Imperium':('[UnityEngine.UI.dll]UnityEngine.Canvas.cctor:Before','[Assembly-CSharp.dll]Game.GameState.Awake:After'),
                'Tsunami':('[Assembly-CSharp.dll]MainMenu.Awake:After','[Assembly-CSharp.dll]MainMenu.Awake:After')
            }[self.game]
            tags=dict(ModsDirectory='Mods', ModInfo='Info.json', GameExe=self.profiles[0]['exe'], EntryPoint=entry,
                      StartingPoint=start, HarmonyVersion='2.2')
            if self.game=='Meridian':
                tags['UIStartingPoint']='[Assembly-CSharp.dll]Game.UI.UIMainMenuManager.OnyxStart:After'
                if len(text)>16384:
                    raise ValueError()
            if self.game=='Imperium':
                hooks=('UIStartingPoint','TextureReplacingPoint','SessionStartPoint','SessionStopPoint')
                if path.stat().st_size>65536 or root.get('Name')!='Tyranny' or any(root.findtext(k) for k in hooks):
                    raise ValueError()
            if root.tag!='Config' or any(len(root.findall(k))!=1 or root.findtext(k)!=v for k,v in tags.items()):
                raise ValueError()
        except (ET.ParseError,ValueError):
            self.issue('manager_config','Restore the selected game’s UMM configuration. Check case, paths and startup methods.',n)

    def loaders(self):
        bep=self.mode!=_U
        umm=self.mode!=_BE
        self.proxy(bep)
        for n,key,active in ((_BEP+'BepInEx.dll','BepInEx',bep),(self.umm,'Unity Mod Manager',umm)):
            actual=self.hashed(n)
            self.report[key]=next((k for k,v in _PINS.items() if v==actual and k.startswith(key)),'unrecognized' if actual else 'absent')
            if actual and not active:
                self.issue('inactive_loader','Check that this loader is inactive and no conflicting startup files remain.',n,'warning')
        if bep:
            v='5.4.23.5' if self.game=='Tsunami' else '5.4.23.6'
            self.dep(_BEP+'BepInEx.dll','BepInEx '+v,'bep_version')
            self.dep(_BOOT,'Preloader '+v,'preloader')
        if umm:
            self.dep(self.umm,'Unity Mod Manager '+('0.33.5' if self.game=='Imperium' else '0.33.4'),'umm_version')
            self.dep(self.manager+'dnlib.dll','dnlib','dnlib')
            if self.game=='Imperium':
                self.dep(self.manager+'Newtonsoft.Json.dll','Newtonsoft.Json','json_dependency')
            self.manager_config()
        harmony=[_BEP+'0Harmony.dll',self.manager+'0Harmony.dll',Path(self.profiles[0]['managed']).parent.as_posix()+'/0Harmony.dll','0Harmony.dll']
        self.dep(harmony[0 if bep else 1],'HarmonyX 2.9.0.0' if bep else 'Harmony 2.2.2.0','harmony')
        self.report['harmony']=[n for n in harmony if self.regular(n)]


    def installed(self):
        for n,h in self.want.items():
            actual=self.hashed(n)
            if n.endswith('.cfg') and actual:
                cfg=self.ini(n)
                if any(values.get('enabled','true').lower() not in ('true','false') for values in cfg.values()):
                    self.issue('invalid_setting','Review yes/no settings. Use true or false.',n)
            if h==actual:
                continue
            if n.endswith('.enabled'):
                self.issue('marker','Restore the exact pairing marker last, after the complete paired layout is in place.',n)
            elif n.endswith('.cfg') and actual:
                if actual in self.all[n]:
                    self.issue('preset','This matches the other preset. Confirm your intended Torment profile.',n,'warning')
                else:
                    self.issue('custom_setting','Back up and compare changes. Keep your intentional overrides.',n,'warning')
            elif '/Localization/' in n or '/Languages/' in n:
                self.issue('language','Restore missing language files. Keep personal translations separately.',n,'warning' if actual else 'error')
            elif n.endswith(('.dll','.exe','/Info.json')):
                self.issue('missing_host' if not actual else 'host_variant','Restore the exact selected host, bridge and matching runtime files as one set.',n)
            else:
                self.issue('payload','Compare with Install.tsv. Preserve edits before restoring files.',n,'warning' if actual else 'error')
        for n in self.mods.values():
            if n not in self.want and self.regular(n):
                self.issue('stale_marker' if n.endswith('.enabled') else 'mixed_layout',
                           'Move the other layout’s Toolkit files and markers to your backup.',n)

    def extras(self):
        ids={}
        names={Path(n).name.lower() for n in self.mods.values() if n.endswith('.dll')}
        names.add('infinitywatcher.dll')
        hashes={h for n,hs in self.all.items() if n.endswith('.dll') for h in hs}
        seen=0
        for tree in ('BepInEx/plugins','BepInEx/patchers','Mods',self.manager.rstrip('/')):
            base=self.root/tree
            p=self.root
            for part in tree.split('/'):
                p=p/part
                if _link(p):
                    self.issue('link','Review linked plugin paths manually.',tree)
                    break
            else:
                if not base.is_dir():
                    continue
                for folder,dirs,files in os.walk(base,onerror=self._raise):
                    for name in list(dirs):
                        if _link(Path(folder)/name):
                            dirs.remove(name)
                            self.issue('link','Review linked plugin paths manually.',tree)
                    seen+=len(files)+len(dirs)
                    if seen>10000:
                        self.issue('partial_scan','Too many plugin files. Check for duplicates manually.',tree)
                        return
                    for name in files:
                        low=name.lower()
                        if not (low.endswith('.dll') or low=='info.json'):
                            continue
                        n=(Path(folder)/name).relative_to(self.root).as_posix()
                        path=self.regular(n)
                        if not path:
                            continue
                        if low=='info.json':
                            try:
                                obj=json.loads(_read_text(path))
                                key=str(obj.get('Id','')).lower()
                                if key:
                                    if key in ids:
                                        self.issue('duplicate_id','Two UMM profiles share a mod ID. Back up and isolate competing copies.',tree)
                                    ids[key]=n
                            except (ValueError,AttributeError,RecursionError):
                                self.issue('external_info','Review unreadable mod metadata before launch.',tree,'warning')
                        elif low=='0harmony.dll':
                            if n.lower() not in [h.lower() for h in self.report['harmony']]:
                                self.report['harmony'].append(tree+'/…/0Harmony.dll')
                        elif n.lower() not in self.mods and not n.startswith(self.manager):
                            if low in names:
                                self.issue('duplicate_host','Move other copies of Toolkit assemblies outside the game.',tree)
                            elif low in ('dnlib.dll','unitymodmanager.dll','bepinex.dll','bepinex.preloader.dll'):
                                self.issue('duplicate_dependency','Review private loader copies with the mod author.',tree)
                            elif path.stat().st_size<=32*1024*1024:
                                buf=path.read_bytes()
                                if sha(buf) in hashes:
                                    self.issue('duplicate_host','A second Toolkit binary was found. Move backups outside the game.',tree)
                                elif b'BepInPlugin' in buf and any(b'\x01\x00'+bytes([len(key)])+key.encode('ascii') in buf for key in _PLUGIN_IDS[self.game]):
                                    self.issue('duplicate_plugin_id','A DLL appears to declare an existing Toolkit plugin ID. Isolate it for review.',tree)
                                else:
                                    self.report['otherPlugins']+=1
                            else:
                                self.report['otherPlugins']+=1
        if self.report['otherPlugins']:
            self.issue('external_mods','Keep unrelated mods. Confirm independent startup and behavior from each loader’s current logs.','', 'warning')
        if len(self.report['harmony'])>1:
            self.issue('multiple_harmony','Back up extra Harmony copies outside the active tree. In coexistence retain only BepInEx/core/0Harmony.dll.')

    @staticmethod
    def _raise(e):
        raise e

    def inspect(self,game_root):
        self.files={}
        self.hashes={}
        self.root=Path(game_root)
        game=self.game
        d=self.report=dict(game=_NAMES[game],requested=self.mode,
            preset=('First' if self.first else 'Standard') if game=='Tsunami' else None,
            storefront='unverified',version='unknown',findings=[],otherPlugins=0,
            scope='Offline files only. Startup, mod callbacks and launcher working directory require a live check.')
        exe=self.profiles[0]['exe']
        if any(_link(n) for n in (self.root,*self.root.parents)):
            self.issue('link','Use a real game directory without junctions or symbolic links.')
            return d
        if game=='Tsunami' and not self.regular(exe) and self.regular('WIN/'+exe):
            self.root=self.root/'WIN'
            self.files.clear()
            self.issue('working_directory','Use WIN as the working directory and the destination for all paths. Inspecting WIN.','','warning')
        if not self.regular(exe):
            self.issue('wrong_root','Use the launch folder containing '+exe+'. Torment on Steam uses WIN.')
            return d
        player=exe
        managed=self.profiles[0]['managed']
        if self.regular(managed) and self.regular(Path(managed).with_name('Assembly-CSharp-firstpass.dll').as_posix()):
            matches=[p for p in self.profiles if p['exeHash']==self.hashed(exe)]
            if matches and matches[0].get('player64'):
                player='Tyranny64.exe'
            if self.regular(player):
                d['architecture']=_arch(self.root/player)
                if d['architecture']!='x64':
                    self.issue('player_architecture','Use the Windows x64 player.',player)
                try:
                    check(not _link(self.root/'WIN'),'Review linked working directory.')
                    reference(self.root,self.profiles)
                    if not matches:
                        raise ValueError()
                    d.update(storefront=matches[0]['store'],version=matches[0]['version'])
                except ValueError:
                    self.issue('game_reference','Verify launcher, player and both managed game libraries against one supported release.')
            else:
                self.issue('player_missing','Restore the verified x64 game player.',player)
        else:
            self.issue('managed_missing','Restore both managed game libraries using storefront verification.',managed)
        self.loaders()
        self.installed()
        self.extras()
        candidates={m:{n for n in self.mods.values() if n in values} for m,values in self.layouts.items()}
        present={n for n in self.mods.values() if self.regular(n)}
        d['fileLayout']=next((m for m,paths in candidates.items() if paths==present),'mixed, absent or incomplete')
        return d

def diagnose(archive,mode,game_root,first=None):
    """Read only. No game code is loaded and no report is persisted."""
    try:
        profiles,rows=_release(Path(archive))
        scanner=_Inspector(profiles,rows,mode,first)
    except (OSError,ValueError,KeyError,TypeError,IndexError,zipfile.BadZipFile):
        return dict(findings=[dict(severity='error',code='distribution',file='',
                    recovery='Use the matching original ZIP and helper, one layout and a preset for Torment only.')])
    try:
        return scanner.inspect(game_root)
    except (OSError,ValueError,RuntimeError):
        scanner.issue('inspection_failed','Check local read permissions, links and locked files. The inspection is incomplete.')
        return scanner.report

def _diagnostic_cli():
    p=argparse.ArgumentParser(description='Read-only installation inspection. Does not launch or modify a game.')
    p.add_argument('archive',type=Path)
    p.add_argument('layout',choices=[_BE,_U,_CO])
    p.add_argument('--diagnose',action='store_true',required=True)
    p.add_argument('--game-root',type=Path,required=True)
    p.add_argument('--json',action='store_true')
    preset=p.add_mutually_exclusive_group()
    preset.add_argument('--first',dest='first',action='store_true')
    preset.add_argument('--standard',dest='first',action='store_false')
    p.set_defaults(first=None)
    a=p.parse_args()
    result=diagnose(a.archive,a.layout,a.game_root,a.first)
    findings=result['findings']
    if a.json:
        print(json.dumps(result,indent=2))
    else:
        if hasattr(sys.stdout,'reconfigure'):
            sys.stdout.reconfigure(errors='replace')
        for k,v in result.items():
            if k!='findings' and v is not None:
                print(k,'=',v)
        for f in findings:
            print(f['severity'].upper(),f['code'],f['file'],f['recovery'])
        if not findings:
            print('No known installation issue found. Confirm startup in fresh logs.')
    return 2 if any(f['severity']=='error' for f in findings) else int(bool(findings))

if __name__=='__main__' and '--diagnose' in sys.argv:
    raise SystemExit(_diagnostic_cli())
# END INFINITY READ ONLY DIAGNOSTICS


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('archive',type=Path)
    p.add_argument('layout',choices=['BepInEx','UMM','Coexistence'])
    p.add_argument('output',type=Path,help='new folder outside the game')
    preset=p.add_mutually_exclusive_group()
    preset.add_argument('--first',dest='first',action='store_true',help='Torment fresh profile only')
    preset.add_argument('--standard',dest='first',action='store_false',help='Torment expanded defaults including local diagnostics')
    p.set_defaults(first=None)
    p.add_argument('--game-root',type=Path,help='optional read-only game fingerprint comparison')
    a=p.parse_args()
    try:stage(a.archive,a.layout,a.output,a.first,a.game_root)
    except (ValueError,OSError,zipfile.BadZipFile,KeyError) as e:p.error(str(e))

