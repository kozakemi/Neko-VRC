"""Packaged headless backend entry point; UI lives in Neko-VRC.exe."""
import sys
if __name__ == '__main__':
    if '--steamvr-setup' in sys.argv:
        from srv.steamvr_launcher import setup_main
        sys.exit(setup_main())
    else:
        from neko_recovery_patch import install
        install()
        from srv.desktop_backend import main
        main()
