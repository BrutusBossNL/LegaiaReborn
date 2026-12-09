#include "quickmenu.hpp"
#include "ps2/reborn_text.hpp"

#include <cassert>
#include <cstdint>
#include <fstream>
#include <map>
#include <string>

namespace {
void check_boot_text_pack() {
    using namespace ps2::reborn;
    std::vector<BootTextSlot> slots{{0x37e168, {'O', 'l', 'd', 0}}, {0x390290, {'T', 'w', 'o', 0}}};
    std::vector<std::uint8_t> pack(boot_text_magic.begin(), boot_text_magic.end());
    const auto word = [&](std::uint32_t value) {
        for (unsigned byte = 0; byte < 4; ++byte) pack.push_back(static_cast<std::uint8_t>(value >> (byte * 8)));
    };
    word(2);
    word(slots[0].offset);
    word(3);
    pack.insert(pack.end(), {'N', 'e', 'w'});
    word(slots[1].offset);
    word(3);
    pack.insert(pack.end(), {'T', '/', 'o'});
    assert(!merge_boot_text(slots, pack) && slots[0].bytes[0] == 'O');
    pack[pack.size() - 2] = 'w';
    assert(merge_boot_text(slots, pack) && slots[0].bytes[0] == 'N' && slots[0].bytes[3] == 0);
    pack.push_back(0);
    assert(!merge_boot_text(slots, pack));
}

void check_party_cheats() {
    using namespace ps2::reborn;
    constexpr std::uint32_t lang = 0x003fb7d0, maya = lang + 0x48, party = 0x003fdc9c, money = 0x003fc3b8;
    std::map<std::uint32_t, std::uint32_t> memory{
        {lang, 180}, {lang + 2, 60}, {lang + 4, 20}, {lang + 6, 3},
        {maya, 255}, {maya + 2, 170}, {money, 500},
        {party, 0}, {party + 1, 0xff}, {party + 2, 0xff}, {party + 3, 0xff}, {party + 4, 0xff},
    };
    const auto read = [&](std::uint32_t address) { return memory[address]; };
    const auto write = [&](std::uint32_t address, std::uint32_t value) { memory[address] = value; };
    StatCaps stats;
    const auto run = [&](std::uint32_t mask) { stats.apply(mask, read, read, read, write, write); };
    assert(!matches_us_boot({}));
    assert(award_xp(24, 1) == 24 && award_xp(24, 25) == 600);
    assert(award_xp(999999, 50) == 9999999);
    constexpr std::uint32_t battle_ids = 0x00314808, battle_lang = 0x0041752c, battle_maya = battle_lang + 0xb0;
    memory[battle_ids] = 0;
    memory[battle_ids + 4] = 1;
    memory[battle_ids + 8] = 5;
    memory[battle_lang] = 180;
    memory[battle_lang + 0x34] = 20;
    memory[battle_maya] = 255;
    memory[battle_maya + 0x34] = 60;
    run(member_option(0, 0) | member_option(0, 3) | member_option(1, 2) | cash);
    assert(memory[lang] == 9999 && memory[lang + 2] == 60);
    assert(memory[lang + 4] == 20 && memory[lang + 6] == 20);
    assert(memory[battle_lang] == 9999 && memory[battle_lang + 0x34] == 20);
    assert(memory[maya + 2] == 170 && memory[money] == 9999999);
    memory[party + 1] = 1;
    memory[money] -= 50;
    run(member_option(0, 1) | member_option(0, 2) | member_option(1, 2) | cash);
    assert(memory[lang] == 180 && memory[lang + 2] == 180);
    assert(memory[lang + 4] == 9999 && memory[maya + 2] == 255 && memory[money] == 9999999);
    assert(memory[battle_lang] == 180 && memory[battle_lang + 0x34] == 180);
    assert(memory[battle_maya + 0x34] == 255);
    run(0);
    assert(memory[lang + 4] == 20 && memory[money] == 9999999);

    memory[lang + 0x22] = 100;
    memory[battle_lang + 0x60] = 5;
    memory[lang + field_offsets[art_blocks]] = 53;
    memory[battle_lang + battle_offsets[art_blocks]] = 53;
    memory[battle_lang + battle_offsets[art_blocks] + battle_current_delta] = 53;
    memory[battle_lang + battle_offsets[def_low]] = 20;
    memory[battle_lang + battle_offsets[def_low] + battle_current_delta] = 24;
    party_overrides[0][str].store(80);
    party_overrides[0][art_blocks].store(14);
    party_overrides[0][def_high].store(60);
    apply_party_editor(infinite_ap(0), read, read, read, write, write, write);
    assert(memory[lang + 8] == 80 && memory[battle_lang + 0x0c] == 80);
    assert(memory[battle_lang + 0x0c + battle_current_delta] == 80);
    assert(memory[battle_lang + 0x10] == 60 && memory[battle_lang + 0x14] == 20);
    assert(memory[battle_lang + 0x18] == 40 && memory[battle_lang + 0x18 + battle_current_delta] == 42);
    assert(memory[battle_lang + 0x60] == 100 && memory[lang + 0x23] == 100);
    assert(memory[lang + field_offsets[art_blocks]] == 252);
    assert(memory[battle_lang + battle_offsets[art_blocks]] == 252);
    assert(memory[battle_lang + battle_offsets[art_blocks] + battle_current_delta] == 252);
    assert(stat_snapshot[0][art_blocks].load() == ((14u << 16) | 14u));
    memory[lang + 8] = 37;
    memory[battle_lang + 0x0c] = 41;
    memory[battle_lang + 0x0c + battle_current_delta] = 45;
    apply_field_overrides(0, read, write);
    assert(memory[lang + 8] == 80);
    apply_party_editor(0, read, read, read, write, write, write);
    assert(memory[battle_lang + 0x0c] == 80);
    party_overrides[0][str].store(0);
    party_overrides[0][art_blocks].store(0);
    party_overrides[0][def_high].store(0);
    apply_party_editor(0, read, read, read, write, write, write);
    assert(memory[lang + 8] == 37 && memory[battle_lang + 0x0c] == 41);
    assert(memory[battle_lang + 0x0c + battle_current_delta] == 45);
    assert(memory[lang + field_offsets[art_blocks]] == 53);
    assert((stat_snapshot[0][art_blocks].load() & 65535u) == 2);
    constexpr auto lang_weight = lang + 0x20, maya_weight = maya + 0x20;
    memory[lang_weight] = 86;
    memory[maya_weight] = 73;
    party_overrides[0][weight].store(120);
    party_overrides[1][weight].store(unlimited_weight | 90);
    apply_party_editor(0, read, read, read, write, write, write);
    assert(memory[lang_weight] == 120 && memory[maya_weight] == weight_limit);
    assert(stat_snapshot[0][weight].load() == ((weight_limit << 16) | 120u));
    party_overrides[1][weight].store(90);
    apply_party_editor(0, read, read, read, write, write, write);
    assert(memory[maya_weight] == 90);
    party_overrides[0][weight].store(0);
    party_overrides[1][weight].store(0);
    apply_party_editor(0, read, read, read, write, write, write);
    assert(memory[lang_weight] == 86 && memory[maya_weight] == 73);
    PartyOverrides stored{};
    read_party_override(stored, party_override_key(0, str), "80");
    read_party_override(stored, party_override_key(4, art_blocks), "14");
    read_party_override(stored, party_override_key(4, art_blocks), "15");
    read_party_override(stored, party_override_key(0, str), "80junk");
    read_party_override(stored, party_override_key(1, weight), "346");
    read_party_override(stored, party_override_key(1, weight), "512");
    assert(stored[1][weight] == (unlimited_weight | 90));
    assert(stored[0][str] == 80 && stored[4][art_blocks] == 14);
    assert(protect_battle_hp(prevent_ko, battle_lang + 0x34, 0, read) == 1);
    assert(protect_battle_hp(member_option(0, 2), battle_lang + 0x34, 0, read) == 180);
    assert(protect_battle_hp(prevent_ko, battle_lang + 0x34, 38, read) == 38);
    assert(protect_battle_hp(prevent_ko, battle_lang + 2 * 0xb0 + 0x34, 0, read) == 0);
}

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

    check_party_cheats();
    check_boot_text_pack();
    Values values;
    values.cheats_available = true;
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
    menu.move(1);
    assert(menu.side() == Command::ui_language);
    menu.move(1);
    assert(menu.choose() == Command::game_language);
    values.ui_language = 3;
    menu.draw(1920, 1080, values, picture);
    assert(menu.select_tab_at(picture.x + 5 * picture.width / 8, picture.y + picture.height / 5));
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
    assert(menu.choose() == Command::cheat_cash);
    menu.move(1);
    assert(menu.choose() == Command::cheat_xp);
    menu.move(1);
    assert(menu.choose() == Command::cheat_prevent_ko);
    menu.move(1);
    assert(menu.choose() == Command::cheat_unlimited_items);
    menu.move(1);
    assert(menu.choose() == Command::cheat_free_combine);
    menu.move(1);
    assert(menu.choose() == Command::none && menu.quit_armed());
    assert(menu.switch_tab(1));
    assert(!menu.quit_armed());
    values.party_values[ps2::reborn::hp] = (180u << 16) | 155u;
    values.party_values[ps2::reborn::ap] = (100u << 16) | 49u;
    values.cheat_mask = ps2::reborn::infinite_ap(0);
    menu.draw(1920, 1080, values, picture);
    if (argc > 1) write_bmp(std::string(argv[1]) + "/party.bmp", picture);
    menu.move(2);
    assert(menu.choose() == Command::stat_hp);
    menu.move(9);
    assert(menu.choose() == Command::stat_def_low);
    menu.move(1);
    assert(menu.choose() == Command::stat_art_blocks);
    menu.move(1);
    assert(menu.choose() == Command::stat_weight);
    menu.move(1);
    assert(menu.choose() == Command::cheat_max_hp);
    menu.move(1);
    assert(menu.choose() == Command::cheat_max_mp);
    assert(menu.switch_tab(1));
    menu.move(1);
    assert(menu.side() == Command::resolution);
}
