// Compiled by CI against the real Windows headers: the numbers must equal the ones in src/PadDeck/Native.cs.
#include <windows.h>
#include <hidusage.h>
#include <hidpi.h>
#include <stddef.h>
#define AT(t, f, n) static_assert(offsetof(t, f) == n, #t "." #f)
#define SIZE(t, n) static_assert(sizeof(t) == n, #t)
SIZE(HIDP_VALUE_CAPS, 72);
AT(HIDP_VALUE_CAPS, UsagePage, 0); AT(HIDP_VALUE_CAPS, ReportID, 2); AT(HIDP_VALUE_CAPS, LinkCollection, 6); AT(HIDP_VALUE_CAPS, IsRange, 12);
AT(HIDP_VALUE_CAPS, BitSize, 18); AT(HIDP_VALUE_CAPS, Units, 36); AT(HIDP_VALUE_CAPS, LogicalMin, 40); AT(HIDP_VALUE_CAPS, LogicalMax, 44);
AT(HIDP_VALUE_CAPS, PhysicalMin, 48); AT(HIDP_VALUE_CAPS, PhysicalMax, 52); AT(HIDP_VALUE_CAPS, NotRange.Usage, 56); AT(HIDP_VALUE_CAPS, Range.UsageMax, 58);
SIZE(HIDP_CAPS, 64);
AT(HIDP_CAPS, InputReportByteLength, 4); AT(HIDP_CAPS, NumberLinkCollectionNodes, 44); AT(HIDP_CAPS, NumberInputButtonCaps, 46); AT(HIDP_CAPS, NumberInputValueCaps, 48);
SIZE(RID_DEVICE_INFO, 32); AT(RID_DEVICE_INFO, hid.usUsagePage, 20); AT(RID_DEVICE_INFO, hid.usUsage, 22);
SIZE(RAWINPUTHEADER, 24); SIZE(RAWINPUTDEVICELIST, 16); SIZE(RAWINPUTDEVICE, 16); AT(RAWHID, bRawData, 8);
SIZE(INPUT, 40); SIZE(KBDLLHOOKSTRUCT, 24); SIZE(MSLLHOOKSTRUCT, 32); SIZE(WNDCLASSEXW, 80); SIZE(BLENDFUNCTION, 4); SIZE(MONITORINFO, 40);
static_assert(HIDP_STATUS_SUCCESS == 0x00110000 && HidP_Input == 0, "HidP");
static_assert(HID_USAGE_PAGE_DIGITIZER == 0x0D && HID_USAGE_DIGITIZER_TOUCH_PAD == 0x05 && HID_USAGE_DIGITIZER_TIP_SWITCH == 0x42 && HID_USAGE_GENERIC_X == 0x30 && HID_USAGE_GENERIC_Y == 0x31, "usages");
static_assert(RID_INPUT == 0x10000003 && RIDI_PREPARSEDDATA == 0x20000005 && RIDI_DEVICEINFO == 0x2000000B && RIDEV_INPUTSINK == 0x100 && RIDEV_DEVNOTIFY == 0x2000, "raw input");
int main() { return 0; }
