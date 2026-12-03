'''Avatar-name-scoped zone selections; unknown avatars always use any zone.'''

def selected_zones(channel, avatar_name):
    profiles = channel.get('zone_profiles')
    if profiles is None:
        return channel.get('socket_zone', '*'), channel.get('plug_zone', '*')
    selected = profiles.get(avatar_name, {}) if avatar_name else {}
    return selected.get('socket_zone', '*'), selected.get('plug_zone', '*')

