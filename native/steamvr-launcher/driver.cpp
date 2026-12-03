// Functional reconstruction of the launch-only Neko-VRC SteamVR provider.
// This is new source, not a claim to recover the upstream author's original C++.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <shlobj.h>
#include <filesystem>
#include <string>
#include <vector>
#include <cstring>
#pragma warning(push, 0)
#include "vendor/openvr_driver.h"
#pragma warning(pop)

namespace {
std::wstring Read(const std::filesystem::path& path, const wchar_t* field) {
    std::vector<wchar_t> value(32768);
    const auto count = GetPrivateProfileStringW(L"launch", field, L"", value.data(),
                                               static_cast<DWORD>(value.size()), path.c_str());
    return std::wstring(value.data(), count);
}

void LaunchConfiguredProgram() {
    PWSTR roaming = nullptr;
    if (FAILED(SHGetKnownFolderPath(FOLDERID_RoamingAppData, 0, nullptr, &roaming))) return;
    const auto path = std::filesystem::path(roaming) / L"Neko-VRC" / L"steamvr" / L"launch.ini";
    CoTaskMemFree(roaming);
    if (Read(path, L"owner") != L"Neko-VRC" || Read(path, L"enabled") != L"1") return;
    const auto executable = Read(path, L"executable");
    const auto arguments = Read(path, L"arguments");
    if (executable.empty() || executable.find_first_of(L"\r\n\"") != std::wstring::npos ||
        arguments.find_first_of(L"\r\n") != std::wstring::npos) return;
    const auto attributes = GetFileAttributesW(executable.c_str());
    if (attributes == INVALID_FILE_ATTRIBUTES || (attributes & FILE_ATTRIBUTE_DIRECTORY)) return;
    std::wstring command = L"\"" + executable + L"\"";
    if (!arguments.empty()) command += L" " + arguments;
    STARTUPINFOW startup{};
    startup.cb = sizeof(startup);
    PROCESS_INFORMATION process{};
    const auto directory = std::filesystem::path(executable).parent_path().wstring();
    // Explicit application name; no shell, no registry autostart, no device API.
    if (CreateProcessW(executable.c_str(), command.data(), nullptr, nullptr, FALSE,
                       CREATE_UNICODE_ENVIRONMENT, nullptr, directory.c_str(), &startup, &process)) {
        CloseHandle(process.hThread);
        CloseHandle(process.hProcess);
    }
}

class Provider final : public vr::IServerTrackedDeviceProvider {
public:
    vr::EVRInitError Init(vr::IVRDriverContext*) override {
        if (!started_) { started_ = true; LaunchConfiguredProgram(); }
        return vr::VRInitError_None;
    }
    void Cleanup() override { started_ = false; }
    const char* const* GetInterfaceVersions() override { return vr::k_InterfaceVersions; }
    void RunFrame() override {}
    bool ShouldBlockStandbyMode() override { return false; }
    void EnterStandby() override {}
    void LeaveStandby() override {}
private:
    bool started_ = false;
};
Provider provider;
}

extern "C" __declspec(dllexport) void* HmdDriverFactory(const char* name, int* error) {
    if (name && std::strcmp(name, vr::IServerTrackedDeviceProvider_Version) == 0) return &provider;
    if (error) *error = vr::VRInitError_Init_InterfaceNotFound;
    return nullptr;
}
