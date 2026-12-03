'''Shared per-user paths; importing this module starts no application services.'''

import os
from pathlib import Path
APP_NAME = 'Neko-VRC'
LEGACY_APP_NAME = 'ShockingVRChat'
PRODUCT_NAME = APP_NAME
CONFIG_FILE_VERSION = 'v2.0'
CONFIG_FILENAME = f'settings-{CONFIG_FILE_VERSION}.yaml'

def roaming_directory():
    if os.environ.get('APPDATA'):
        return Path(os.environ['APPDATA'])
    return Path.home() / 'AppData/Roaming'

def local_directory():
    if os.environ.get('LOCALAPPDATA'):
        return Path(os.environ['LOCALAPPDATA'])
    return Path.home() / 'AppData/Local'

def config_directory():
    return roaming_directory() / APP_NAME

