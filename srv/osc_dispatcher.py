'''Cache OSC routing decisions, never parameter values or output commands.'''

from collections import OrderedDict
from pythonosc.dispatcher import Dispatcher

class CachedDispatcher(Dispatcher):
    def __init__(self, cache_size=8192):
        super().__init__()
        self._routes = OrderedDict()
        self._cache_size = cache_size

    def map(self, *args, **kwargs):
        self._routes.clear()
        return super().map(*args, **kwargs)

    def unmap(self, *args, **kwargs):
        self._routes.clear()
        return super().unmap(*args, **kwargs)

    def set_default_handler(self, *args, **kwargs):
        self._routes.clear()
        return super().set_default_handler(*args, **kwargs)

    def handlers_for_address(self, address_pattern):
        routes = self._routes.get(address_pattern)
        if routes is None:
            routes = tuple(super().handlers_for_address(address_pattern))
            self._routes[address_pattern] = routes
            if len(self._routes) > self._cache_size:
                self._routes.popitem(last=False)
        else:
            self._routes.move_to_end(address_pattern)
        yield from routes


