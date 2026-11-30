/* Internal to t2_hook.c. Native Net::openPort owns one UDP socket in the
   supported client and dedicated builds. No bind interposition or scan of
   unrelated process sockets is involved. All state here is game-thread only. */
static const int *upnp_game_fd;
static const uint16_t *upnp_requested_port;
static pid_t upnp_child;
static int upnp_lifetime = -1, upnp_output = -1;
static struct sockaddr_in upnp_bound;
static ino64_t upnp_inode;
static time_t upnp_retry;
static char upnp_line[INET_ADDRSTRLEN];
static size_t upnp_line_size;
static int upnp_line_overflow;

static void verify_upnp_game_socket(void) {
    const uintptr_t writer = target->dedicated ? 0x081CBA30 : 0x081CE450;
    const uintptr_t global = target->dedicated ? 0x08489DE4 : 0x08494BA4;
    unsigned char expected[] = {0x89, 0x15, 0, 0, 0, 0};  /* mov %edx, socket */
    const uint32_t saved = (uint32_t)global;
    memcpy(expected + 2, &saved, sizeof saved);
    if (memcmp((const void *)writer, expected, sizeof expected) == 0) {
        upnp_game_fd = (const int *)global;
        upnp_requested_port = (const uint16_t *)(global - 2);
    }
}

static void stop_upnp_worker(void) {
    if (upnp_lifetime >= 0) close(upnp_lifetime);  /* EOF asks the helper to remove its own lease */
    if (upnp_output >= 0) close(upnp_output);
    upnp_lifetime = upnp_output = -1;
    upnp_line_size = 0;
    upnp_line_overflow = 0;
    server_upnp_address[0] = 0;
}

static int upnp_private_pipe(int ends[2]) {
    if (pipe2(ends, O_CLOEXEC) != 0) return 0;
    for (int i = 0; i < 2; ++i) {
        if (ends[i] >= 3) continue;
        int copy = fcntl(ends[i], F_DUPFD_CLOEXEC, 3);
        if (copy < 0) { close(ends[0]); close(ends[1]); return 0; }
        close(ends[i]);
        ends[i] = copy;
    }
    return 1;
}

static void start_upnp_worker(const struct sockaddr_in *bound, ino64_t inode) {
    const char *helper = getenv("T2LAUNCH_UPNP_IGD_HELPER");
    if (!helper || helper[0] != '/' || access(helper, X_OK) != 0) {
        fprintf(stderr, "[t2_hook] UPnP helper unavailable; no port mapping created\n");
        return;
    }
    char address[INET_ADDRSTRLEN], port[6];
    if (!inet_ntop(AF_INET, &bound->sin_addr, address, sizeof address)) return;
    snprintf(port, sizeof port, "%u", (unsigned)ntohs(bound->sin_port));
    char *args[] = {(char *)helper, address, port, NULL};
    char **env = helper_environment();
    int input[2], output[2];
    if (!env) return;
    if (!upnp_private_pipe(input)) { free(env); return; }
    if (!upnp_private_pipe(output)) {
        close(input[0]); close(input[1]); free(env); return;
    }
    fcntl(output[0], F_SETFL, O_NONBLOCK);
    long fd_limit = sysconf(_SC_OPEN_MAX);
    pid_t child = fork();
    if (child == 0) {
        if (dup2(input[0], STDIN_FILENO) < 0 || dup2(output[1], STDOUT_FILENO) < 0) _exit(126);
        /* An inherited game socket would keep the old port open even after
           the engine closed it. Do not pass any game descriptors. */
#ifdef SYS_close_range
        if (syscall(SYS_close_range, 3U, ~0U, 0U) != 0)
#endif
        {
            for (int fd = 3; fd < (fd_limit > 0 && fd_limit <= INT_MAX ? fd_limit : 65536); ++fd) close(fd);
        }
        execve(helper, args, env);
        _exit(127);
    }
    free(env);
    close(input[0]); close(output[1]);
    if (child < 0) { close(input[1]); close(output[0]); return; }
    upnp_child = child;
    upnp_lifetime = input[1];
    upnp_output = output[0];
    upnp_bound = *bound;
    upnp_inode = inode;
}

static void poll_upnp_address(void) {
    char data[64];
    ssize_t count = read(upnp_output, data, sizeof data);
    if (count == 0 || (count < 0 && errno != EAGAIN && errno != EINTR)) {
        stop_upnp_worker();
        return;
    }
    for (ssize_t i = 0; i < count; ++i) {
        if (data[i] == '\n') {
            upnp_line[upnp_line_size] = 0;
            struct in_addr address;
            if (!upnp_line_overflow && inet_pton(AF_INET, upnp_line, &address) == 1)
                snprintf(server_upnp_address, sizeof server_upnp_address, "%s", upnp_line);
            else
                server_upnp_address[0] = 0;
            upnp_line_size = 0;
            upnp_line_overflow = 0;
        } else if (data[i] == '\0' || upnp_line_size + 1 >= sizeof upnp_line) {
            upnp_line_overflow = 1;
        } else {
            upnp_line[upnp_line_size++] = data[i];
        }
    }
}

static void upnp_host_tick(void) {
    static time_t last;
    time_t now = time(NULL);
    if (now == last) return;
    last = now;
    if (upnp_child) {
        const pid_t exited = waitpid(upnp_child, NULL, WNOHANG);
        if (exited == upnp_child || (exited < 0 && errno == ECHILD)) {
            const int unexpected = upnp_lifetime >= 0;
            stop_upnp_worker();
            upnp_child = 0;
            if (unexpected) upnp_retry = now + 30;
        }
    }
    struct sockaddr_in bound = {0};
    struct stat64 info;
    socklen_t size = sizeof bound;
    int fd = -1, type = 0;
    socklen_t type_size = sizeof type;
    int hosting = hook_option_bool("server.upnp") && upnp_game_fd && *upnp_requested_port
        && (fd = *upnp_game_fd) >= 0 && fstat64(fd, &info) == 0 && S_ISSOCK(info.st_mode)
        && getsockopt(fd, SOL_SOCKET, SO_TYPE, &type, &type_size) == 0 && type == SOCK_DGRAM
        && getsockname(fd, (struct sockaddr *)&bound, &size) == 0 && size == sizeof bound
        && bound.sin_family == AF_INET && bound.sin_port != 0
        && (ntohl(bound.sin_addr.s_addr) >> 24) != 127;
    if (hosting && !target->dedicated) {
        /* Client and listen-server traffic use the same engine FD. A local
           multiplayer ServerGroup is required; a browser, remote connection
           or single-player mission is not hosting a reachable game. */
        const char *ready = Con__evaluate("return isObject(ServerGroup) && "
            "$HostGameType !$= \"SinglePlayer\" && $CurrentMissionType !$= \"SinglePlayer\";", 0, NULL, 0);
        hosting = ready && strcmp(ready, "1") == 0;
    }
    if (!hosting || (upnp_lifetime >= 0 &&
        (upnp_inode != info.st_ino || upnp_bound.sin_port != bound.sin_port ||
         upnp_bound.sin_addr.s_addr != bound.sin_addr.s_addr))) {
        if (upnp_lifetime >= 0) stop_upnp_worker();
    }
    if (!hosting) return;
    if (upnp_output >= 0) poll_upnp_address();
    if (!upnp_child && now >= upnp_retry) {
        start_upnp_worker(&bound, info.st_ino);
        if (!upnp_child) upnp_retry = now + 30;
    }
}
