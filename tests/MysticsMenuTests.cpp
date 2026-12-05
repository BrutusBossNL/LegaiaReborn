#include "quickmenu.hpp"

#include <cassert>
#include <cstdint>
#include <fstream>
#include <string>

namespace {
void write_bmp(const std::string &path, const quickmenu::Picture &picture) {
    std::ofstream out(path, std::ios::binary);
    const auto put = [&](std::uint32_t value, int bytes) {
        for (int i = 0; i < bytes; ++i) out.put(static_cast<char>(value >> (i * 8)));
    };
    const auto pixels = static_cast<std::uint32_t>(picture.rgba.size() * 4);
    out.write("BM", 2);
    put(54 + pixels, 4);
    put(0, 4);
    put(54, 4);
    put(40, 4);
    put(picture.width, 4);
    put(static_cast<std::uint32_t>(-picture.height), 4);
    put(1, 2);
    put(32, 2);
    for (int i = 0; i < 6; ++i) put(0, 4);
    for (const auto rgba : picture.rgba) {
        put(rgba >> 16, 1);
        put(rgba >> 8, 1);
        put(rgba, 1);
        put(255, 1);
    }
    assert(out.good());
}
}

int main(int argc, char **argv) {
    using namespace quickmenu;
    Menu developer;
    developer.open();
    assert(!developer.switch_tab(1));
    assert(developer.choose() == Command::resume);

    Menu menu;
    menu.set_player(true);
    menu.open();
    assert(menu.choose() == Command::resume);
    for (int row = 0; row < 13; ++row) {
        assert(menu.side() != Command::random_encounters && menu.side() != Command::always_escape);
        menu.move(1);
    }
    menu.move(1);
    assert(menu.side() == Command::resolution);

    Values values;
    values.resolution = "1920 x 1080";
    values.display_mode = "Borderless";
    values.renderer = "Vulkan";
    values.look = "Sharp";
    values.antialias = "FXAA";
    values.hd_textures = "Off";
    values.controller = "Xbox controller";
    Picture picture;
    menu.draw(1920, 1080, values, picture);
    if (argc > 1) write_bmp(std::string(argv[1]) + "/video.bmp", picture);

    assert(menu.switch_tab(1));
    menu.move(3);
    assert(menu.choose() == Command::change_keys);
    assert(!menu.switch_tab(1));
    assert(menu.back());
    assert(menu.choose() == Command::change_keys);
    assert(menu.back());
    menu.draw(1920, 1080, values, picture);
    assert(menu.select_tab_at(picture.x + 5 * picture.width / 6, picture.y + picture.height / 7));
    assert(menu.choose() == Command::resume);
    menu.move(1);
    assert(menu.side() == Command::random_encounters);
    menu.move(1);
    assert(menu.choose() == Command::always_escape);
    assert(menu.side() == Command::always_escape);
    values.always_escape = true;
    menu.draw(1920, 1080, values, picture);
    if (argc > 1) write_bmp(std::string(argv[1]) + "/cheats.bmp", picture);
    menu.draw(640, 480, values, picture);
    assert(picture.width <= 640 && picture.height <= 480);
    menu.move(1);
    assert(menu.choose() == Command::none && menu.quit_armed());
    assert(menu.switch_tab(1));
    assert(!menu.quit_armed());
    menu.move(1);
    assert(menu.side() == Command::resolution);
}
