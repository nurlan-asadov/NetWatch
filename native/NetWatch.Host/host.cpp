#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <shellapi.h>
#include <hostfxr.h>
#include <cstdio>
#include <cstring>
#include <cwchar>
#include <string>
#include <vector>

namespace
{
    int fail(const char* message, int code = 70)
    {
        std::fputs(message, stderr);
        return code;
    }

    bool actual_privileged_token(bool& privileged)
    {
        HANDLE token = nullptr;
        if (!OpenProcessToken(GetCurrentProcess(), TOKEN_QUERY, &token)) return false;
        TOKEN_ELEVATION elevation{};
        DWORD returned = 0;
        const bool read = GetTokenInformation(token, TokenElevation, &elevation, sizeof(elevation), &returned) != FALSE;
        CloseHandle(token);
        if (!read) return false;
        BYTE admin_sid[SECURITY_MAX_SID_SIZE]{};
        DWORD sid_size = sizeof(admin_sid);
        BOOL enabled_admin = FALSE;
        if (!CreateWellKnownSid(WinBuiltinAdministratorsSid, nullptr, admin_sid, &sid_size) ||
            !CheckTokenMembership(nullptr, admin_sid, &enabled_admin)) return false;
        privileged = elevation.TokenIsElevated || enabled_admin;
        return true;
    }

    bool clear_runtime_overrides()
    {
        auto environment = GetEnvironmentStringsW();
        if (!environment) return false;
        std::vector<std::wstring> remove;
        size_t characters = 0;
        for (auto item = environment; *item; item += std::wcslen(item) + 1)
        {
            const std::wstring entry(item);
            characters += entry.size() + 1;
            if (characters > 1024 * 1024 || remove.size() > 4096) { FreeEnvironmentStringsW(environment); return false; }
            const auto delimiter = entry.find(L'=');
            if (delimiter == 0 || delimiter == std::wstring::npos) continue;
            const auto name = entry.substr(0, delimiter);
            for (const auto prefix : { L"DOTNET_", L"CORECLR_", L"COR_", L"COMPlus_" })
            {
                if (_wcsnicmp(name.c_str(), prefix, std::wcslen(prefix)) == 0) { remove.push_back(name); break; }
            }
        }
        FreeEnvironmentStringsW(environment);
        for (const auto& name : remove) if (!SetEnvironmentVariableW(name.c_str(), nullptr)) return false;
        return true;
    }

    bool privileged_role(int argc, wchar_t** argv)
    {
        for (int index = 1; index < argc; ++index)
            for (const auto role : { L"--service", L"--install", L"--uninstall", L"--upgrade", L"--repair" })
                if (std::wcscmp(argv[index], role) == 0) return true;
        return false;
    }

    void HOSTFXR_CALLTYPE safe_host_error(const wchar_t*)
    {
        std::fputs("Stock runtime initialization reported an error.\n", stderr);
    }

    int start()
    {
        bool privileged = false;
        if (!actual_privileged_token(privileged)) return fail("Native token inspection failed.\n");
        // Until protected installation and actual elevated Windows11 acceptance
        // exist, elevated processes exit BEFORE loading any private runtime DLL.
        if (privileged) return fail("Privileged execution is disabled before runtime initialization.\n", 78);
        int argc = 0;
        auto argv = CommandLineToArgvW(GetCommandLineW(), &argc);
        if (!argv) return fail("Native argument parsing failed.\n");
        struct argument_cleanup { wchar_t** value; ~argument_cleanup() { LocalFree(value); } } cleanup{argv};
        if (privileged_role(argc, argv)) return fail("Privileged execution is disabled before runtime initialization.\n", 78);
        if (!clear_runtime_overrides()) return fail("Cannot establish runtime environment policy.\n");
        std::vector<wchar_t> path(32768);
        const DWORD length = GetModuleFileNameW(nullptr, path.data(), static_cast<DWORD>(path.size()));
        if (!length || length >= path.size()) return fail("Native application path is unavailable.\n");
        const std::wstring executable(path.data(), length);
        const auto separator = executable.find_last_of(L'\\');
        if (separator == std::wstring::npos || executable.rfind(L"\\\\", 0) == 0) return fail("Only a local application payload is supported.\n");
        const auto directory = executable.substr(0, separator);
        if (!SetDefaultDllDirectories(LOAD_LIBRARY_SEARCH_SYSTEM32 | LOAD_LIBRARY_SEARCH_USER_DIRS) ||
            !SetDllDirectoryW(L"") || !AddDllDirectory(directory.c_str()) || !SetCurrentDirectoryW(directory.c_str()))
            return fail("Cannot restrict native dependency resolution.\n");
        const auto runtime = directory + L"\\hostfxr.dll";
        const auto managed = directory + L"\\NetWatch.dll";
        const auto library = LoadLibraryExW(runtime.c_str(), nullptr, LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR | LOAD_LIBRARY_SEARCH_SYSTEM32);
        if (!library) return fail("App-local stock runtime is unavailable.\n");
        const auto address = GetProcAddress(library, "hostfxr_main_startupinfo");
        const auto writer_address = GetProcAddress(library, "hostfxr_set_error_writer");
        if (!address || !writer_address) return fail("Pinned stock runtime interface is unavailable.\n");
        hostfxr_main_startupinfo_fn run = nullptr;
        hostfxr_set_error_writer_fn set_error = nullptr;
        static_assert(sizeof(run) == sizeof(address));
        static_assert(sizeof(set_error) == sizeof(writer_address));
        std::memcpy(&run, &address, sizeof(run));
        std::memcpy(&set_error, &writer_address, sizeof(set_error));
        set_error(safe_host_error);
        std::vector<const wchar_t*> arguments;
        for (int index = 0; index < argc; ++index) arguments.push_back(argv[index]);
        // Same process and official stock apphost interface; no runtime fork,
        // child service process, framework-layout conversion or bundle extraction.
        return run(argc, arguments.data(), executable.c_str(), directory.c_str(), managed.c_str());
    }
}

int WINAPI wWinMain(HINSTANCE, HINSTANCE, PWSTR, int)
{
    try { return start(); }
    catch (...) { return fail("Native startup failed without initializing an approved application role.\n"); }
}
