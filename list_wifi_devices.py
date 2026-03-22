#!/usr/bin/env python3
"""
Script pour lister les appareils iOS connectés en WiFi via usbmux
Compatible avec pymobiledevice3 >= 4.x (API async)
"""
import sys
import json
import asyncio
import warnings
warnings.filterwarnings('ignore')

async def main():
    from pymobiledevice3.usbmux import list_devices
    from pymobiledevice3.lockdown import create_using_usbmux

    devices_info = []
    devices = await list_devices()

    for device in devices:
        # Filtre uniquement les appareils réseau (WiFi)
        if device.connection_type != 'Network':
            continue

        device_info = {
            'udid': device.serial,
            'connection_type': device.connection_type,
        }

        try:
            lockdown = await create_using_usbmux(serial=device.serial)
            device_info['name'] = lockdown.display_name or 'iPhone'
            device_info['product_version'] = lockdown.product_version or 'iOS'
            device_info['product_type'] = lockdown.product_type or 'iPhone'
        except Exception as e:
            device_info['name'] = f'iPhone WiFi ({device.serial[:8]})'
            device_info['product_version'] = 'Network'
            device_info['product_type'] = 'iOS'
            device_info['error'] = str(e)

        devices_info.append(device_info)

    print(json.dumps(devices_info, indent=2))

try:
    asyncio.run(main())
except Exception as e:
    print(json.dumps({'error': str(e)}), file=sys.stderr)
    sys.exit(1)
