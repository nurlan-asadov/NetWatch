#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <shellapi.h>
#include <shlobj.h>
#include <aclapi.h>
#include <hostfxr.h>
#include <cstdio>
#include <cstring>
#include <cwchar>
#include <string>
#include <vector>

namespace
{
    bool protected_startup_verified = false;
    struct held_payload
    {
        std::vector<HANDLE> handles;
        ~held_payload() { for (const auto handle : handles) CloseHandle(handle); }
    };

    bool trusted_sid(PSID sid, PSID installer)
    {
        return sid && IsValidSid(sid) && (IsWellKnownSid(sid, WinLocalSystemSid) ||
            IsWellKnownSid(sid, WinBuiltinAdministratorsSid) || EqualSid(sid, installer));
    }

    bool check_object(const std::wstring& path, bool payload, PSID installer, held_payload& held, bool& directory)
    {
        if (held.handles.size() >= 4096) return false;
        const auto handle = CreateFileW(path.c_str(), READ_CONTROL | FILE_READ_ATTRIBUTES,
            payload ? FILE_SHARE_READ : FILE_SHARE_READ | FILE_SHARE_WRITE, nullptr, OPEN_EXISTING,
            FILE_FLAG_OPEN_REPARSE_POINT | FILE_FLAG_BACKUP_SEMANTICS, nullptr);
        if (handle == INVALID_HANDLE_VALUE) return false;
        held.handles.push_back(handle);
        BY_HANDLE_FILE_INFORMATION info{};
        if (!GetFileInformationByHandle(handle, &info) || (info.dwFileAttributes & FILE_ATTRIBUTE_REPARSE_POINT)) return false;
        directory = (info.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) != 0;
        if (!directory && info.nNumberOfLinks != 1) return false;
        PSID owner = nullptr;
        PACL dacl = nullptr;
        PSECURITY_DESCRIPTOR descriptor = nullptr;
        if (GetSecurityInfo(handle, SE_FILE_OBJECT, OWNER_SECURITY_INFORMATION | DACL_SECURITY_INFORMATION,
            &owner, nullptr, &dacl, nullptr, &descriptor) != ERROR_SUCCESS) return false;
        struct descriptor_cleanup { PSECURITY_DESCRIPTOR value; ~descriptor_cleanup() { LocalFree(value); } } cleanup{descriptor};
        if (!trusted_sid(owner, installer) || !dacl || !IsValidAcl(dacl)) return false;
        const DWORD mutation = WRITE_DAC | WRITE_OWNER | DELETE | FILE_DELETE_CHILD | GENERIC_WRITE | GENERIC_ALL |
            (payload ? FILE_WRITE_DATA | FILE_APPEND_DATA | FILE_WRITE_EA | FILE_WRITE_ATTRIBUTES : 0);
        for (DWORD index = 0; index < dacl->AceCount; ++index)
        {
            void* raw = nullptr;
            if (!GetAce(dacl, index, &raw)) return false;
            const auto header = static_cast<ACE_HEADER*>(raw);
            if (header->AceFlags & INHERIT_ONLY_ACE) continue;
            if (header->AceType == ACCESS_DENIED_ACE_TYPE) continue; // Denials cannot grant mutation.
            if (header->AceType != ACCESS_ALLOWED_ACE_TYPE || header->AceSize < sizeof(ACCESS_ALLOWED_ACE)) return false;
            const auto allow = static_cast<ACCESS_ALLOWED_ACE*>(raw);
            if ((allow->Mask & mutation) && !trusted_sid(&allow->SidStart, installer)) return false;
        }
        return true;
    }

    bool check_tree(const std::wstring& path, PSID installer, held_payload& held, unsigned depth = 0)
    {
        if (depth > 32) return false;
        bool directory = false;
        if (!check_object(path, true, installer, held, directory)) return false;
        if (!directory) return true;
        WIN32_FIND_DATAW entry{};
        const auto search = FindFirstFileW((path + L"\\*").c_str(), &entry);
        if (search == INVALID_HANDLE_VALUE) return GetLastError() == ERROR_FILE_NOT_FOUND;
        struct search_cleanup { HANDLE value; ~search_cleanup() { FindClose(value); } } cleanup{search};
        do
        {
            if (std::wcscmp(entry.cFileName, L".") == 0 || std::wcscmp(entry.cFileName, L"..") == 0) continue;
            if (!check_tree(path + L"\\" + entry.cFileName, installer, held, depth + 1)) return false;
        } while (FindNextFileW(search, &entry));
        return GetLastError() == ERROR_NO_MORE_FILES;
    }

    bool protect_installed_payload(const std::wstring& executable, const std::wstring& directory, held_payload& held)
    {
        wchar_t program_files[MAX_PATH]{};
        if (FAILED(SHGetFolderPathW(nullptr, CSIDL_PROGRAM_FILES, nullptr, SHGFP_TYPE_CURRENT, program_files))) return false;
        const auto expected_directory = std::wstring(program_files) + L"\\NetWatch";
        if (_wcsicmp(directory.c_str(), expected_directory.c_str()) != 0 ||
            _wcsicmp(executable.c_str(), (expected_directory + L"\\NetWatch.exe").c_str()) != 0) return false;
        DWORD sid_bytes = 0, domain_chars = 0;
        SID_NAME_USE use{};
        LookupAccountNameW(nullptr, L"NT SERVICE\\TrustedInstaller", nullptr, &sid_bytes, nullptr, &domain_chars, &use);
        if (!sid_bytes || sid_bytes > SECURITY_MAX_SID_SIZE || domain_chars > 1024) return false;
        std::vector<BYTE> installer(sid_bytes);
        std::vector<wchar_t> domain(domain_chars);
        if (!LookupAccountNameW(nullptr, L"NT SERVICE\\TrustedInstaller", installer.data(), &sid_bytes, domain.data(), &domain_chars, &use)) return false;
        for (auto parent = std::wstring(program_files);;)
        {
            bool is_directory = false;
            if (!check_object(parent, false, installer.data(), held, is_directory) || !is_directory) return false;
            const auto slash = parent.find_last_of(L'\\');
            if (slash == std::wstring::npos || parent.size() == 3) break;
            parent = slash == 2 ? parent.substr(0, 3) : parent.substr(0, slash);
        }
        return check_tree(directory, installer.data(), held);
    }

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
        int argc = 0;
        auto argv = CommandLineToArgvW(GetCommandLineW(), &argc);
        if (!argv) return fail("Native argument parsing failed.\n");
        struct argument_cleanup { wchar_t** value; ~argument_cleanup() { LocalFree(value); } } cleanup{argv};
        if (privileged_role(argc, argv) && !privileged) return fail("Privileged execution requires a protected administrative installation.\n", 78);
        if (!clear_runtime_overrides()) return fail("Cannot establish runtime environment policy.\n");
        std::vector<wchar_t> path(32768);
        const DWORD length = GetModuleFileNameW(nullptr, path.data(), static_cast<DWORD>(path.size()));
        if (!length || length >= path.size()) return fail("Native application path is unavailable.\n");
        const std::wstring executable(path.data(), length);
        const auto separator = executable.find_last_of(L'\\');
        if (separator == std::wstring::npos || executable.rfind(L"\\\\", 0) == 0) return fail("Only a local application payload is supported.\n");
        const auto directory = executable.substr(0, separator);
        held_payload payload;
        if (privileged && !protect_installed_payload(executable, directory, payload))
            return fail("Privileged execution requires a complete protected payload.\n", 78);
        if (!SetDefaultDllDirectories(LOAD_LIBRARY_SEARCH_SYSTEM32 | LOAD_LIBRARY_SEARCH_USER_DIRS) ||
            !SetDllDirectoryW(L"") || !AddDllDirectory(directory.c_str()) || !SetCurrentDirectoryW(directory.c_str()))
            return fail("Cannot restrict native dependency resolution.\n");
        protected_startup_verified = privileged;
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

extern "C" __declspec(dllexport) int __cdecl NetWatchNativeStartupVerified()
{
    return protected_startup_verified ? 1 : 0;
}

int WINAPI wWinMain(HINSTANCE, HINSTANCE, PWSTR, int)
{
    try { return start(); }
    catch (...) { return fail("Native startup failed without initializing an approved application role.\n"); }
}
